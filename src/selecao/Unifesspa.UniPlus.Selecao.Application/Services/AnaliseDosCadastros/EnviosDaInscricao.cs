namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Domain.Interfaces;

/// <summary>Os envios que a inscrição tinha quando os documentos foram lidos.</summary>
internal sealed record EnviosVistos(Guid InscricaoId, int Quantos);

/// <summary>
/// Os envios da inscrição, contados pelos comprovantes emitidos. Quem lê os documentos antes das travas confere de novo sob elas: um
/// envio entre uma contagem e a outra significa que a leitura pode estar desatualizada.
/// </summary>
public sealed class EnviosDaInscricao(IComprovanteDaInscricaoRepository comprovantes)
{
    internal async Task<EnviosVistos> LerAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        new(inscricaoId, await ContarAsync(inscricaoId, cancellationToken).ConfigureAwait(false));

    internal async Task<bool> ChegouOutroDepoisAsync(EnviosVistos vistos, CancellationToken cancellationToken) =>
        await ContarAsync(vistos.InscricaoId, cancellationToken).ConfigureAwait(false) != vistos.Quantos;

    private async Task<int> ContarAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        int daInscricao = (await comprovantes.ObterEmissoesAsync([inscricaoId], cancellationToken).ConfigureAwait(false)).Count;
        int dasConvocacoes = (await comprovantes.ContarComprovantesDasConvocacoesAsync(inscricaoId, cancellationToken).ConfigureAwait(false))
            .Sum(static formulario => formulario.Quantos);
        return daInscricao + dasConvocacoes;
    }
}
