using System;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Presentation
{
    /// <summary>
    /// One hand's button and what the pointer did while it was down, frame by frame, turned into a press,
    /// a flick and a release. Reads no device, so that every way a slow frame can cut a gesture short
    /// can be tested. Positions are in pixels.
    /// </summary>
    public sealed class HandGesture
    {
        private readonly Hand _hand;
        private bool  _down, _follows;      // _follows: the pointer pressed it and has not flicked yet
        private float _fromX, _fromY, _lastX, _lastY;

        public HandGesture(Hand hand) => _hand = hand;

        /// <summary>Lets go without anything more being read from it.</summary>
        public void LetGo(DuelEngine engine)
        {
            if (!_down) return;
            _down = _follows = false;
            engine.HandRelease(_hand);
        }

        /// <param name="held">The button or key is down now.</param>
        /// <param name="clicked">It went down since the last frame, even if it is up again.</param>
        /// <param name="byPointer">It is the pointer's own button, so that moving means something.</param>
        /// <param name="height">Of the screen: a flick is a share of it.</param>
        public void Frame(DuelEngine engine, bool held, bool clicked, bool byPointer, float x, float y, float height)
        {
            if (!_down && (held || clicked))
            {
                _down    = true;
                _follows = byPointer;
                // Down and up again within this frame: where it went down is lost, the frame before is the nearest known.
                (_fromX, _fromY) = held ? (x, y) : (_lastX, _lastY);
                engine.HandPress(_hand);
            }
            if (_down)
            {
                // Before the release too: a quick flick can begin and end between two frames.
                if (_follows) Flick(engine, x - _fromX, y - _fromY, height);
                if (!held) LetGo(engine);
            }
            (_lastX, _lastY) = (x, y);
        }

        private void Flick(DuelEngine engine, float x, float y, float height)
        {
            float least = GameConfig.FlickScreenFraction * height;
            if (x * x + y * y < least * least) return;
            _follows = false;
            // The fight itself refuses a flick once the press has become a hold.
            engine.HandFlick(_hand, Math.Abs(x) >= Math.Abs(y) ? (x < 0f ? CastWay.Left : CastWay.Right)
                                                               : (y > 0f ? CastWay.Rising : CastWay.Falling));
        }
    }
}
