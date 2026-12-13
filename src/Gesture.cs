using System;
using System.Collections.Generic;

namespace SnapKey
{
    internal sealed class Gesture
    {
        private int previous;
        internal readonly Preferences Config;
        internal readonly List<Direction> Moves = new List<Direction>();
        internal Zone Target = Zone.Keep;
        internal IntPtr Window;
        internal bool Cancelled, Started;
        internal bool HasAction { get { return Target != Zone.Keep || Moves.Count > 0; } }
        internal Gesture(Preferences prefs = null) { Config = prefs ?? new Preferences(); }

        internal bool Accepts(int key)
        {
            return key != 0 && (Config.ForKey(key) != Zone.Keep || Array.IndexOf(Config.Cross,key) >= 0);
        }

        internal void Add(int key)
        {
            if (Cancelled) return;
            Started = true;
            int move = Array.IndexOf(Config.Cross,key);
            if (move >= 0 && (!Config.Twice[move] || previous == key))
            {
                if (Moves.Count >= 24) { Cancelled = true; return; }
                Moves.Add((Direction)move);
                previous = 0;
                Target = Config.Landing;
                return;
            }
            Target = Config.ForKey(key);
            previous = key;
        }

        internal Gesture Copy()
        {
            var copy = new Gesture(Config) { Window = Window, Target = Target, Started = Started, Cancelled = Cancelled };
            copy.Moves.AddRange(Moves);
            return copy;
        }

        internal Display Destination(IList<Display> screens, Display source)
        {
            foreach (Direction d in Moves)
            {
                var next = Layout.Neighbour(screens, source, d);
                if (next == null && Config.Wrap)
                {
                    // Follow the reverse path to the other end of the same row or column.
                    Direction opposite = (Direction)((int)d ^ 1);
                    Display cursor = source;
                    for (int step=0;step<screens.Count;++step)
                    {
                        var previousScreen = Layout.Neighbour(screens, cursor, opposite);
                        if (previousScreen == null) break;
                        cursor = next = previousScreen;
                    }
                }
                if (next == null) return null;
                source = next;
            }
            return source;
        }
    }

    internal sealed class KeyState
    {
        internal const int Caps = 20;
        private readonly bool[] consumed = new bool[256];
        private readonly Preferences config;
        private readonly Action<Gesture, bool> notify;
        private readonly Action tapKey;
        private readonly Func<IntPtr> foreground;
        private Gesture gesture;
        private bool tap, bypass;
        private readonly int modifierMask;

        internal KeyState(Preferences config, Action<Gesture, bool> notify, Action tapKey, Func<IntPtr> foreground)
        {
            this.config = config;
            this.notify = notify;
            this.tapKey = tapKey;
            this.foreground = foreground;
            modifierMask = Bindings.Modifiers(config.Trigger);
        }

        private void End()
        {
            if (gesture != null && gesture.Started && !gesture.Cancelled) notify(gesture.Copy(),true);
            gesture = null;
        }

        // Native modifiers are forwarded so unrelated application shortcuts still work.
        // 'maskBefore' excludes the current keyboard event in WH_KEYBOARD_LL.
        internal bool Handle(int key, bool up, int maskBefore)
        {
            int bit = Bindings.Modifiers(key);
            if (modifierMask != 0 && bit != 0)
            {
                bool part = config.Trigger < 256 ? key == config.Trigger : (bit & modifierMask) != 0;
                if (up && part) { End(); return false; }
                if (!up && part && (maskBefore | bit) == modifierMask && gesture == null)
                {
                    gesture = new Gesture(config);
                    return false;
                }
            }
            return Process(key,up,modifierMask == 0 ? maskBefore != 0 : maskBefore != modifierMask);
        }

        internal bool Process(int key, bool up, bool otherModifier)
        {
            if (modifierMask == 0 && key == config.Trigger)
            {
                if (!up && gesture == null && !bypass)
                {
                    if (otherModifier) { bypass = true; return false; }
                    gesture = new Gesture(config);
                    tap = true;
                }
                if (bypass) { if (up) bypass = false; return false; }
                if (gesture == null) return false;
                if (up)
                {
                    bool standalone = tap && !otherModifier;
                    End();
                    if (standalone) tapKey();
                }
                return true;
            }
            if (consumed[key])
            {
                if (up) consumed[key] = false;
                return true;
            }
            if (up || gesture == null || gesture.Cancelled) return false;
            tap = false;
            if (otherModifier || !gesture.Accepts(key))
            {
                gesture.Cancelled = true;
                if (gesture.Started) notify(gesture.Copy(),true);
                return consumed[key] = (key == 27 || key == config.Cancel) && gesture.Started;
            }
            if (!gesture.Started) gesture.Window = foreground();
            gesture.Add(key);
            consumed[key] = true;
            notify(gesture.Copy(), false);
            return true;
        }
    }
}
