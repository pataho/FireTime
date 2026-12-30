// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Desktop;

/// <summary>FIFO handoff from the serial worker to the UI owner. The UI can drain
/// synchronously after joining the worker, even if a dispatcher job is still pending.</summary>
internal sealed class SerialCallbackQueue(Action<Action> schedule)
{
    private readonly object gate = new();
    private readonly Queue<Action> pending = new();
    private bool scheduled;

    public void Enqueue(Action callback)
    {
        lock (gate)
        {
            pending.Enqueue(callback);
            if (scheduled) return;
            scheduled = true;
        }
        schedule(Drain);
    }

    // Called only on the UI thread, never concurrently with another consumer.
    public void Drain()
    {
        while (true)
        {
            Action next;
            lock (gate)
            {
                if (pending.Count == 0)
                {
                    scheduled = false;
                    return;
                }
                next = pending.Dequeue();
            }
            next();
        }
    }
}
