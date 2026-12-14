// Bevestigingsdialogen gebruiken de ingebouwde modalfunctie van de browser.
export function showModal(dialog) {
    if (!dialog?.isConnected)
        return;

    dialog.showModal();
}
