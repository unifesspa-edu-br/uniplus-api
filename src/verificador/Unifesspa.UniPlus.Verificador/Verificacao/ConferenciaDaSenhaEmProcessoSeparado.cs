namespace Unifesspa.UniPlus.Verificador.Verificacao;

using Unifesspa.UniPlus.Verificador.Pdf;

/// <summary>Confere a senha do PDF no processo de leitura, que abre o arquivo pelo caminho.</summary>
public sealed class ConferenciaDaSenhaEmProcessoSeparado : IConferenciaDaSenhaDoPdf
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(10);

    private readonly ProcessoDeLeitura _leitura;

    public ConferenciaDaSenhaEmProcessoSeparado(ProcessoDeLeitura leitura)
    {
        ArgumentNullException.ThrowIfNull(leitura);
        _leitura = leitura;
    }

    public async Task<RespostaSobreASenha> ConferirAsync(FileStream pdf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pdf);

        // O outro processo só lê o que já saiu da memória deste.
        await pdf.FlushAsync(cancellationToken).ConfigureAwait(false);
        int? codigo = await _leitura.ExecutarAsync([LeituraDaSenhaDoPdf.Comando, pdf.Name], Prazo, cancellationToken).ConfigureAwait(false);
        return codigo switch
        {
            null => RespostaSobreASenha.NaoConcluida,
            LeituraDaSenhaDoPdf.AbreSemSenha => RespostaSobreASenha.AbreSemSenha,
            LeituraDaSenhaDoPdf.PedeSenha => RespostaSobreASenha.PedeSenha,
            _ => throw new InvalidOperationException($"A conferência da senha do PDF terminou com o código inesperado {codigo}."),
        };
    }
}
