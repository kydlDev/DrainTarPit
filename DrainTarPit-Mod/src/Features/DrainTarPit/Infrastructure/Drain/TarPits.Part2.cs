// TarPits.Part2.cs - more members of TarPits (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

internal static partial class TarPits
{
    // The pit's worker thread rewrites m_depths under m_meshDataLock; every read / write here takes it too. IL of
    // LiquidVolume.UpdateThread / Update (assembly_valheim.dll): the game does Monitor.Enter / Monitor.TryEnter on this
    // field, i.e. it is a plain object used as a Monitor (NOT a System.Threading.Mutex - the old code cast it to a
    // Mutex, got null and so took no lock at all, which let the sim thread overwrite drained / deposited depths).
    // Monitor is re-entrant, so callers that already hold it (DrainLocal / RefillTick) are fine. A Mutex is still
    // handled in case a future game version changes the field type.
    internal sealed class Held : IDisposable
    {
        private readonly object _o;
        private readonly bool _taken;

        internal Held(object o)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Held.Held(o={o})");
            }

            _o = o;
            if (_o == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Held.Held: returns (line 405) - inputs (o={o})");
                }

                return;
            }

            var mx = _o as Mutex;
            if (mx != null)
            {
                mx.WaitOne();
                _taken = true;
            }
            else
            {
                Monitor.Enter(_o, ref _taken);
            }
        }

        public void Dispose()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Held.Dispose: taken={_taken}");
            }

            if (!_taken)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Held.Dispose: returns (line 434) - when !_taken: _taken={_taken}");
                }

                return;
            }

            var mx = _o as Mutex;
            if (mx != null)
            {
                mx.ReleaseMutex();
            }
            else
            {
                Monitor.Exit(_o);
            }
        }
    }
}
