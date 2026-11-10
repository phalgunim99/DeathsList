using UnityEditor;
using UnityEngine;

/// <summary>
/// Reading-system test setup: a three-page signable transfer form on a desk in the cell house atrium, between
/// the two legs of the atrium patrol, so a guard walks past while the player reads.
/// </summary>
public static partial class BlackridgeBuilder
{
    const string TestDocumentPath = "Assets/Resources/Documents/TEST_TransferForm.asset";
    static readonly Vector3 ReadingDesk = new Vector3(80f, 0.05f, 22.5f);

    /// <summary>Created once; never overwritten, so edits to the asset survive rebuilds.</summary>
    static Document EnsureTestDocument()
    {
        var doc = AssetDatabase.LoadAssetAtPath<Document>(TestDocumentPath);
        if (doc != null) return doc;
        System.IO.Directory.CreateDirectory("Assets/Resources/Documents");
        AssetDatabase.Refresh();

        doc = ScriptableObject.CreateInstance<Document>();
        doc.id = "TEST_TransferForm";
        doc.title = "Transfer of custody (test)";
        doc.canBeSigned = true;
        doc.pages.Add(new DocumentPage
        {
            text = "CORRAN SECURE TRANSPORT LTD\nTRANSFER OF CUSTODY - FORM CST-4\n\nSubject: VALE, A.    No. 4471\n" +
                   "Last recorded phone activity: 7:52 p.m.\nFrom: HMP Blackridge\nTo: Ashford Secure Hospital\n\n" +
                   "I consent to the transfer described overleaf.\n\nSignature of subject: ______________________",
            markableLines = { new MarkableLine { id = "time_752", textLine = 4 } },
        });
        doc.pages.Add(new DocumentPage
        {
            text = "CONDITIONS OF TRANSFER\n\n1. The subject will be moved at night, without notice to family.\n" +
                   "2. Personal property travels separately and may be held.\n3. Visits are suspended until assessment is complete.\n" +
                   "4. Date of transfer: 11 November (struck through) 10 November\n\n" +
                   "Authorised: Director, HMP Blackridge",
        });
        doc.pages.Add(new DocumentPage
        {
            text = "ANNEX: CALL LOG EXTRACT\n\nInternal line 214, evening of the incident:\n" +
                   "8:47 p.m. - incoming call, 40 seconds, not answered\n9:05 p.m. - no activity\n\n" +
                   "Not for disclosure to the subject.",
            markableLines = { new MarkableLine { id = "time_847", textLine = 3 } },
        });
        doc.onSignedAfterReadingAll = new[] { new FlagEffect { flag = "read_all_transfer_pages", op = FlagOp.SetTrue } };
        doc.markRules.Add(new MarkRule { lines = new[] { "time_752", "time_847" }, effects = new[] { new FlagEffect { flag = "marked_847", op = FlagOp.SetTrue } } });
        AssetDatabase.CreateAsset(doc, TestDocumentPath);
        AssetDatabase.SaveAssets();
        return doc;
    }

    static void BuildReadingTest(Transform parent)
    {
        var doc = EnsureTestDocument();
        var root = Child(parent, "ReadingTest");
        var wood = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_BR_Wood.mat");
        var sheetMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_BR_SignWhite.mat");

        GameObject Part(string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.renderingLayerMask = InteriorLayer;
            return go;
        }

        Part("Desk", ReadingDesk + Vector3.up * 0.375f, new Vector3(1.2f, 0.75f, 0.7f), wood);
        var sheet = Part("TransferForm", ReadingDesk + new Vector3(-0.2f, 0.756f, 0f), new Vector3(0.21f, 0.012f, 0.297f), sheetMat);
        var di = sheet.AddComponent<DocumentInteractable>();
        var so = new SerializedObject(di);
        so.FindProperty("document").objectReferenceValue = doc;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
