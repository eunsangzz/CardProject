using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneController : MonoBehaviour
{
    public void MainScene()
    {
        GameSessionLauncher.ReturnToMenu();
    }

    public void MainSecne()
    {
        GameSessionLauncher.ReturnToMenu();
    }

    public void StartBtn()
    {
        GameSessionLauncher.StartNewGame(false);
    }

    public void TutoBtn()
    {
        GameSessionLauncher.StartNewGame(true);
    }
    public void ExitGame()
    {
        Application.Quit();
    }
}
