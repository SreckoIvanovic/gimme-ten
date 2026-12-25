using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace GimmeTen.UI;

/// <summary>For people who have the screen read to them, for example by Narrator. Without such a program nothing happens.</summary>
internal static class Narration
{
    public static void Say(UIElement element, string text)
    {
        if (!AutomationPeer.ListenerExists(AutomationEvents.Notification)) return;
        UIElementAutomationPeer.CreatePeerForElement(element)?
            .RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, text, "GimmeTen");
    }
}
