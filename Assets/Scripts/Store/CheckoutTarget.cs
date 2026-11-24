using System;
using UnityEngine;

// Route a click on a checkout item, payment or drawer control to its counter action.
public sealed class CheckoutTarget : MonoBehaviour
{
    public string Prompt { get; private set; }
    Action activate;

    public void Configure(string prompt, Action action)
    {
        Prompt = prompt;
        activate = action;
    }

    public void Click()
    {
        activate?.Invoke();
    }
}
