using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SwallowsAnimationCallback : MonoBehaviour
{
    private CarpetLevelMenu menu;

    public void Bind(CarpetLevelMenu owner)
    {
        menu = owner;
    }

    public void OnSwallowsAnimationFinished()
    {
        if (menu == null)
        {
            menu = GetComponentInParent<CarpetLevelMenu>();
        }
        if (menu != null)
        {
            menu.CompleteSwallowsEndingGate();
        }
    }
}
