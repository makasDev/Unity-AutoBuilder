using System;
using System.Reflection;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Optional agent-bus gate for the build menu items. When the consuming
/// project has the com.makasdev.agent-bus package installed, the 'build'
/// lease is honoured: a menu build refuses while another live session holds
/// the lease, and takes the lease itself when it is free (released when the
/// build + upload finish, success or failure). When the package is absent -
/// most other users of this package - nothing is checked and builds behave
/// exactly as before.
///
/// The bus is found by reflection (Unity has no optional assembly reference)
/// through the stable MakasDev.AgentBus.AgentBusApi contract:
///   string TryEnterBuild(string owner, int ttlMinutes)  -> null = proceed
///   void   ExitBuild(string owner)
/// Human control (a "pause agents" freeze) is deliberately NOT checked: the
/// owner's own menu builds must keep working, and the menu path cannot tell
/// a human invocation from an agent's.
/// </summary>
public static class AgentBusBuildGate
{
    private const string ApiTypeName = "MakasDev.AgentBus.AgentBusApi";
    private const string ApiAssemblyName = "MakasDev.AgentBus";
    private const int TtlMinutes = 90;

    // Non-null while this Editor process holds the lease.
    private static string _owner;
    private static bool _loggedAbsent;

    /// <summary>
    /// True when the build may proceed. Takes the 'build' lease when the bus
    /// is present. When false, the refusal has already been logged - the
    /// caller should simply return. Call <see cref="Exit"/> in a finally
    /// block after a true result.
    /// </summary>
    public static bool TryEnter(string actionName)
    {
        MethodInfo enter = FindApiMethod("TryEnterBuild");
        if (enter == null)
        {
            if (!_loggedAbsent)
            {
                _loggedAbsent = true;
                Debug.Log("[AutoBuilder] agent bus not present - building ungated (install com.makasdev.agent-bus to serialise builds between agent sessions).");
            }
            return true;
        }

        try
        {
            _owner = ResolveOwner();
            string refusal = (string)enter.Invoke(null, new object[] { _owner, TtlMinutes });
            if (refusal != null)
            {
                Debug.LogError("[AutoBuilder] " + actionName + " refused by the agent bus: " + refusal);
                return false;
            }
            Debug.Log("[AutoBuilder] holds the agent bus 'build' lease as " + _owner +
                      " for " + TtlMinutes + " min during " + actionName + " (freed when it finishes).");
            return true;
        }
        catch (Exception e)
        {
            _owner = null;
            Debug.LogError("[AutoBuilder] agent bus gate error: " + e.GetBaseException().Message +
                           " - refusing the build rather than racing another session.");
            return false;
        }
    }

    /// <summary>
    /// Releases the lease taken by <see cref="TryEnter"/>. Idempotent, and a
    /// no-op when the bus is absent or no lease was taken.
    /// </summary>
    public static void Exit()
    {
        if (string.IsNullOrEmpty(_owner)) return;
        string owner = _owner;
        _owner = null;

        MethodInfo exit = FindApiMethod("ExitBuild");
        if (exit == null) return;
        try
        {
            exit.Invoke(null, new object[] { owner });
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AutoBuilder] could not release the agent bus 'build' lease (" + owner +
                             "): " + e.GetBaseException().Message + " - it will lapse with the TTL.");
        }
    }

    private static MethodInfo FindApiMethod(string methodName)
    {
        Type api = FindApiType();
        if (api == null) return null;
        return api.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
    }

    private static Type _apiType;
    private static bool _apiTypeResolved;

    private static Type FindApiType()
    {
        // Resolved once per domain load; a domain reload resets the cache.
        if (_apiTypeResolved) return _apiType;
        _apiTypeResolved = true;

        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetName().Name != ApiAssemblyName) continue;
            _apiType = assembly.GetType(ApiTypeName, false);
            if (_apiType != null) break;
        }
        return _apiType;
    }

    /// <summary>
    /// Lease identity for menu builds: the machine user by default (matches
    /// the agent-bus CLI's default owner format), overridable with
    /// AUTOBUILDER_LEASE_OWNER for scripted/CI-style invocations.
    /// </summary>
    private static string ResolveOwner()
    {
        string configured = Environment.GetEnvironmentVariable("AUTOBUILDER_LEASE_OWNER");
        if (!string.IsNullOrEmpty(configured)) return configured.ToLowerInvariant();
        return (Environment.UserName + "@" + Environment.MachineName).ToLowerInvariant();
    }
}