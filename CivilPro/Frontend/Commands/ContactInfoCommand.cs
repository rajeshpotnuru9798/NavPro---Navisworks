using Autodesk.AutoCAD.Runtime;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class ContactInfoCommand
    {
#if AUTOCAD_HOST
        [CommandMethod("CIVILPRO_ACAD_CONTACTINFO", CommandFlags.Session)]
#else
        [CommandMethod("CIVILPRO_CONTACTINFO", CommandFlags.Session)]
#endif
        public void ShowContactInfo()
        {
            try
            {
                using (var dialog = new ContactInfoDialog()) CadApplication.ShowModalDialog(dialog);
            }
            catch (System.Exception ex)
            {
                var document = CadApplication.DocumentManager.MdiActiveDocument;
                if (document != null) document.Editor.WriteMessage("\n[CivilPro] Contact Info could not open: {0}\n{1}\n", ex.Message, ContactInfoDialog.ContactMessage);
                else CadApplication.ShowAlertDialog(ContactInfoDialog.ContactMessage + "\n\nDialog could not open: " + ex.Message);
            }
        }
    }
}
