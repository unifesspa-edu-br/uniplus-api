namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que já se sabe de uma pessoa nas bancas de uma chamada: a que bancas foi, o que o ato publicou e o que o parecer decidiu.</summary>
public sealed class LeituraDaPessoaNasBancas(
    IEncaminhamentosDaConvocacaoRepository encaminhamentos,
    IResultadosDasAvaliacoesRepository resultados,
    IAvaliacoesDaConvocacaoRepository avaliacoes,
    ICifradorDoParecer cifrador,
    IConvocacaoReader convocacoes)
{
    internal async Task<IReadOnlyList<Guid>> BancasParaOndeFoiAsync(Guid inscricaoId, Guid chamadaId, CancellationToken cancellationToken)
    {
        IReadOnlyList<EncaminhamentoDaConvocacao> daChamada = await encaminhamentos
            .ListarDaInscricaoNaChamadaAsync(inscricaoId, chamadaId, cancellationToken).ConfigureAwait(false);

        return [.. daChamada.Select(static encaminhamento => encaminhamento.BancaId).Distinct()];
    }

    internal Task<IReadOnlyList<ResultadoPublicadoDaAvaliacao>> LinhasDoAtoAsync(
        AtoDoProcesso ato, Guid inscricaoId, CancellationToken cancellationToken) =>
        resultados.ListarDoAtoAsync(ato.ProcessoSeletivoId, ato.Id, [inscricaoId], cancellationToken);

    internal async Task<bool> ParecerDeferidoAsync(Guid parecerId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ParecerDaBanca> pareceres = await avaliacoes.ListarPareceresAsync([parecerId], cancellationToken).ConfigureAwait(false);
        ParecerDaBanca parecer = pareceres.Single();

        return (await cifrador.DecifrarParecerAsync(parecer.Id, parecer.Conteudo, cancellationToken).ConfigureAwait(false)).Deferida;
    }

    internal async Task<bool> FoiConvocadaAsync(Guid inscricaoId, Guid chamadaId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);

        return daInscricao.Any(convocacao => convocacao.ChamadaId == chamadaId);
    }
}
