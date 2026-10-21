using System.IO;
using System;
using UnityEngine;

public class DataController : MonoBehaviour
{
    private static GameObject _container;
    private static DataController _instance;

    public static DataController instance
    {
        get
        {
            if(_instance == null)
            {
                _instance = FindObjectOfType<DataController>();
                if (_instance != null)
                {
                    _container = _instance.gameObject;
                    DontDestroyOnLoad(_container);
                }
                else
                {
                    _container = new GameObject("DataController");
                    DontDestroyOnLoad(_container);
                    _instance = _container.AddComponent<DataController>();
                }
                _instance.EnsureLoaded();
            }

            return _instance;

        }
    }

    [Header("Save")]
    public string GameDataFileName = "CardWorldSave.json";

    [SerializeField] private GameData _gameData;

    public GameData gameData
    {
        get
        {
            EnsureLoaded();
            return _gameData;
        }
    }

    private string GetFilePath()
    {
        return Path.Combine(Application.persistentDataPath, GameDataFileName);
    }

    private void EnsureLoaded()
    {
        if (_gameData != null)
        {
            _gameData.EnsureRuntimeDefaults();
            return;
        }

        _gameData = new GameData();
        _gameData.EnsureRuntimeDefaults();
    }

    // Session entry owns loading. The legacy count-only file is never overwritten.
    public void ReplaceData(GameData data)
    {
        _gameData = data ?? new GameData();
        _gameData.EnsureRuntimeDefaults();
    }
    public void LoadData() => GameSessionLauncher.ContinueGame();
    public void SaveData() => GameSaveController.RequestSave();

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        _container = gameObject;
        DontDestroyOnLoad(gameObject);

        EnsureLoaded();
    }
}

