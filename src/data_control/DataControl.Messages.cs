using _3SK.CONTRACTS;
using _3SK.UI;

namespace _3SK.DATA_CONTROL;

public partial class DataControl
{
    private async Task HandleMessageFromUI(IUI2DataControl message, CancellationToken cancellationToken)
    {
        switch (message)
        {
            case UpdateSampleRoot updateSampleRootMsg:
                // Auch wenn der Ordner nicht existiert, bekommt die UI am Ende Finished (LoadingProgress.Report)
                progress.Begin();
                await OpenSampleRoot(
                    updateSampleRootMsg.SampleRootPath, cancellationToken);
                break;

            case RebaseSampleRoot rebaseSampleRootMsg:
                progress.Begin();
                await RebaseLibrary(
                    rebaseSampleRootMsg.OldSampleRoot, rebaseSampleRootMsg.NewSampleRoot, cancellationToken);
                break;

            case RequestSampleRescan:
                await RescanSampleRoot(
                    persistentData.SampleRoot, cancellationToken);
                break;

            case RequestSampleRoot:
                Send(new SendSampleRoot(settings.LastSampleRoot ?? new FolderPath()));
                break;

            case SaveUIState saveUIStateMsg:
                settings.UIState = saveUIStateMsg.UIState;
                settings.Save();
                break;

            case RequestUIState:
                Send(new SendUIState(settings.UIState ?? new UIState()));
                break;

            case RequestPlotUpdate requestPlotUpdateMsg:
                lastPlotRequest = requestPlotUpdateMsg;

                // Nur die letzte direkt aufeinanderfolgende Anfrage braucht eine Berechnung.
                if (ui2datacontrol.TryPeek(out var nextMessage) && nextMessage is RequestPlotUpdate)
                {
                    break;
                }

                progress.BeginSilentlyIfInactive();

                // Die letzte Anfrage bleibt bis zum Abschluss der offenen Analysen vorgemerkt.
                if (analysisRequests.HasPending)
                {
                    plotDataChanged = true;
                    break;
                }

                await SendPlotUpdate(requestPlotUpdateMsg, cancellationToken);
                break;

            case RequestDuplicates:
                Send(new SendDuplicates(DuplicateFiles.FindGroups(persistentData.Samples)));
                break;

            case DeleteDuplicate deleteDuplicateMsg:
                var error = DeleteDuplicateFile(deleteDuplicateMsg.Sample.FullPath);
                Send(new SendDuplicates(DuplicateFiles.FindGroups(persistentData.Samples), error));
                break;
        }
    }
}
