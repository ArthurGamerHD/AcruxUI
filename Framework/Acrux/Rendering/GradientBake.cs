using System;
using System.Threading;
using Acrux.Toolkit.Server;
using VRageMath;

namespace Acrux.Rendering
{
    // Paints rows [top, bottom) of the canvas. Several bands of one canvas run at once on worker threads, so a painter
    // may only read what it captured and write its own rows.
    internal delegate void GradientRowPainter(PixelCanvas canvas, int top, int bottom);

    // A gradient texture painted off the render thread. Painting every texel at display size takes up to seconds on
    // the game thread when many screens stream in together, so the rows are split into bands painted in the background
    // into a private buffer; the render thread copies the finished buffer into the texture the next time it draws.
    // Until then the texture is not available and the Border draws its fallback.
    internal sealed class GradientBake : IDynamicTexture
    {
        const int MinBandTexels = 32 * 1024;
        const int MaxBands = 8;

        const int Painting = 0;
        const int Painted = 1;
        const int Uploaded = 2;
        const int Failed = 3;
        const int Disposed = 4;

        readonly IDynamicTexture _texture;
        readonly object _upload = new object();
        byte[] _pixels;
        int _state;
        int _remaining;
        int _bandFailed;

        GradientBake(IDynamicTexture texture)
        {
            _texture = texture;
        }

        internal static GradientBake Start(IDynamicTexture texture, GradientRowPainter painter)
        {
            var bake = new GradientBake(texture);
            Vector2I size = texture.Size;
            if (size.X <= 0 || size.Y <= 0)
            {
                bake._state = Failed;
                return bake;
            }

            byte[] pixels = new byte[size.X * size.Y * 4];
            bake._pixels = pixels;
            int bands = Math.Max(1, Math.Min(MaxBands, Math.Min(size.Y, size.X * size.Y / MinBandTexels)));
            int rows = (size.Y + bands - 1) / bands;
            bands = (size.Y + rows - 1) / rows;
            bake._remaining = bands;

            Action<Action> background = ExternalInterop.RunInBackground;
            for (int band = 0; band < bands; band++)
            {
                int top = band * rows;
                int bottom = Math.Min(size.Y, top + rows);
                Action work = () => bake.PaintBand(painter, pixels, size, top, bottom);
                if (background == null)
                {
                    work();
                    continue;
                }
                try
                {
                    background(work);
                }
                catch (Exception)
                {
                    work();
                }
            }
            // Without a background runner every band is already painted: upload now, as the synchronous bake did.
            bake.TryComplete();
            return bake;
        }

        void PaintBand(GradientRowPainter painter, byte[] pixels, Vector2I size, int top, int bottom)
        {
            try
            {
                if (Interlocked.CompareExchange(ref _state, Painting, Painting) == Painting)
                    painter(new PixelCanvas(pixels, size.X, size.Y), top, bottom);
            }
            catch (Exception)
            {
                Interlocked.Exchange(ref _bandFailed, 1);
            }
            finally
            {
                // The last band publishes the result; the interlocked operations order the buffer writes before it.
                if (Interlocked.Decrement(ref _remaining) == 0)
                    Interlocked.CompareExchange(ref _state,
                        Interlocked.CompareExchange(ref _bandFailed, 0, 0) == 0 ? Painted : Failed, Painting);
            }
        }

        int State => Interlocked.CompareExchange(ref _state, 0, 0);

        internal bool IsPending
        {
            get
            {
                int state = State;
                return state == Painting || state == Painted;
            }
        }

        // Render thread: true once the painted buffer is in the texture.
        internal bool TryComplete()
        {
            int state = State;
            if (state == Uploaded)
                return true;
            if (state != Painted)
                return false;
            lock (_upload)
            {
                if (State != Painted)
                    return State == Uploaded;
                byte[] pixels = _pixels;
                bool uploaded = false;
                try
                {
                    uploaded = pixels != null && _texture.IsAvailable && _texture.Update(canvas => canvas.CopyFrom(pixels));
                }
                catch (Exception)
                {
                }
                _pixels = null;
                Interlocked.CompareExchange(ref _state, uploaded ? Uploaded : Failed, Painted);
                return uploaded;
            }
        }

        public TextureSource Source => _texture.Source;
        public bool IsAvailable => State == Uploaded && _texture.IsAvailable;
        public Vector2I Size => _texture.Size;

        public bool Update(Action<PixelCanvas> paint)
        {
            return _texture.Update(paint);
        }

        // Bands still running finish into a buffer nobody reads.
        public void Dispose()
        {
            lock (_upload)
            {
                Interlocked.Exchange(ref _state, Disposed);
                _pixels = null;
            }
            _texture.Dispose();
        }
    }
}
