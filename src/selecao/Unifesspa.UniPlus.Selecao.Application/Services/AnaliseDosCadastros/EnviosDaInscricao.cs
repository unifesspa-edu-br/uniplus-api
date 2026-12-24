namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Domain.Interfaces;

/// <summary>
/// Quantos comprovantes a inscrição já emitiu. Quem lê os documentos antes das travas conta de novo sob elas: um envio entre uma
/// contagem e a outra significa que a leitura pode estar desatualizada.
/// </summary>
public sealed class EnviosDaInscricao(IComprovanteDaInscricaoRepository comprovantes)
{
    internal async Task<int> ContarAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        int daInscricao = (await comprovantes.ObterEmissoesAsync([inscricaoId], cancellationToken).ConfigureAwait(false)).Count;
        int dasConvocacoes = (await comprovantes.ContarComprovantesDasConvocacoesAsync(inscricaoId, cancellationToken).ConfigureAwait(false))
            .Sum(static formulario => formulario.Quantos);
        return daInscricao + dasConvocacoes;
    }
}
