using System;
using Unity.Properties;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Assets.Scripts.ImportUtility
{
    public class RoImportUtilityWindow : EditorWindow
    {
        [SerializeField] VisualTreeAsset uxmlDocument;
        [SerializeField] VisualTreeAsset importerRowDocument;
        [SerializeField] VisualTreeAsset reportRowDocument;

        private RoImportUtility importUtility;

        private Label dataPathField;
        private Label profilesPathField;
        private DropdownField profilesDropdown;
        private Toggle forceToggle;

        [MenuItem("Ragnarok/Import Utility", priority = 2)]
        public static void ShowWindow()
        {
            GetWindow<RoImportUtilityWindow>("Ragnarok Import Utility");
        }

        private void OnEnable()
        {
            importUtility = new RoImportUtility();
            importUtility.Setup();
        }

        public void CreateGUI()
        {
            if (uxmlDocument == null) return;

            uxmlDocument.CloneTree(rootVisualElement);

            TryGetElement("data-path-picker", out Button dataPathPicker);
            TryGetElement("profile-path-picker", out Button profilesPathPicker);
            TryGetElement("profile-dropdown", out profilesDropdown);

            dataPathField = rootVisualElement
                .Q<VisualElement>("data-path-label")
                .Q<Label>("Value");

            profilesPathField = rootVisualElement
                .Q<VisualElement>("profile-path-label")
                .Q<Label>("Value");

            TryGetElement("profile-desc", out Label profileDescription);
            TryGetElement("force-toggle", out forceToggle);

            RefreshDropdown();

            var unselectButton = rootVisualElement.Q<Button>("unselect-button");
            var selectButton = rootVisualElement.Q<Button>("select-button");
            var refreshButton = rootVisualElement.Q<Button>("refresh-button");
            var importButton = rootVisualElement.Q<Button>("import-button");

            RefreshImporters();

            SetDataBinding(
                profileDescription,
                importUtility,
                "text",
                nameof(importUtility.SelectedProfileDescription),
                BindingMode.ToTarget
            );

            profilesDropdown.RegisterValueChangedCallback(_ =>
            {
                RefreshSelectedProfile();
            });

            dataPathField?.RegisterValueChangedCallback(evt => importUtility.DataPath = evt.newValue);
            dataPathField.text = importUtility.DataPath;

            profilesPathField?.RegisterValueChangedCallback(evt => importUtility.ProfilesPath = evt.newValue);
            profilesPathField.text = importUtility.ProfilesPath;

            dataPathPicker.clicked += OnSelectDataPath;
            profilesPathPicker.clicked += OnSelectProfilePath;
            unselectButton.clicked += OnUnselectButtonClicked;
            selectButton.clicked += OnSelectButtonClicked;
            refreshButton.clicked += OnRefreshButtonClicked;
            importButton.clicked += OnImportButtonClicked;

            SetDataBinding(
                forceToggle,
                importUtility.Context,
                "value",
                nameof(importUtility.Context.Force),
                BindingMode.TwoWay
            );

            RefreshReportList();
        }

        private void RefreshSelectedProfile()
        {
            importUtility.SelectedProfileIndex = profilesDropdown.index;
            RefreshImporters();
        }

        private void RefreshImporters()
        {
            var importerList = rootVisualElement.Q<VisualElement>("importer-list");
            importerList.Clear();

            foreach (var importer in importUtility.Importers)
            {
                var row = importerRowDocument.Instantiate();
                var toggle = row.Q<Toggle>("Toggle");
                var message = row.Q<Label>("Value");
                importerList.Add(row);

                SetDataBinding(toggle, importer, "value", nameof(importer.Active), BindingMode.TwoWay);

                var selectedProfile = importUtility.Context.Profile;
                var countDisplay = new RoImportCountDisplay(
                    importer.GetProfileResourceCount(selectedProfile),
                    importer.Count);

                SetDataBinding(
                    message,
                    countDisplay,
                    "text",
                    nameof(RoImportCountDisplay.Text),
                    BindingMode.ToTarget);
            }
        }

        private void OnSelectDataPath()
        {
            importUtility.DataPath = SelectFolder("Select Data Path", importUtility.DataPath);
            dataPathField.text = importUtility.DataPath;
        }

        private void OnSelectProfilePath()
        {
            importUtility.ProfilesPath = SelectFolder("Select Profiles Path", importUtility.ProfilesPath);
            profilesPathField.text = importUtility.ProfilesPath;
            RefreshDropdown();
        }

        private void OnRefreshButtonClicked()
        {
            RefreshDropdown();
        }

        private void RefreshDropdown()
        {
            importUtility.LoadProfiles();

            var profiles = importUtility.ProfilesNames;

            profilesDropdown.choices = profiles;
            importUtility.SelectedProfileIndex = profiles.Count == 0 ? -1 : 0;
            profilesDropdown.index = importUtility.SelectedProfileIndex;
        }

        private void RefreshReportList()
        {
            var reportList = rootVisualElement.Q<VisualElement>("report-list");
            reportList.Clear();

            foreach (var importer in importUtility.Importers)
            {
                if (!importer.Finished)
                    continue;

                var row = reportRowDocument.Instantiate();
                var message = row.Q<Label>("Value");
                reportList.Add(row);
                message.text = $"<b>{importer.DisplayName}:</b> "
                    + $"<color=#ccc>{importer.Success} Success, "
                    + $"{importer.Skipped} Skipped, "
                    + $"{importer.Failed} Failed</color>";
            }
        }

        private void OnImportButtonClicked()
        {
            importUtility.StartImport();

            RefreshReportList();
        }

        private void OnUnselectButtonClicked()
        {
            foreach (var importer in importUtility.Importers)
                importer.Active = false;
        }

        private void OnSelectButtonClicked()
        {
            foreach (var importer in importUtility.Importers)
                importer.Active = true;
        }

        private string SelectFolder(string title, string defaultValue = "")
        {
            return EditorUtility.OpenFolderPanel(title, "", defaultValue);
        }

        private bool TryGetElement<T>(string name, out T element, VisualElement root = null) where T : VisualElement
        {
            element = (root ?? rootVisualElement).Q<T>(name);

            if (element == null)
                Debug.LogError($"Element with name '{name}' not found.");

            return element != null;
        }

        private void SetDataBinding(
            VisualElement element,
            object dataSource,
            string targetProperty,
            string dataSourcePath,
            BindingMode bindingMode
        )
        {
            element.SetBinding(targetProperty, new DataBinding()
            {
                dataSource = dataSource,
                dataSourcePath = new PropertyPath(dataSourcePath),
                bindingMode = bindingMode
            });
        }
    }
}
