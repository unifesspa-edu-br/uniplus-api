namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A banca que avalia os cadastros de uma chamada, no lugar em que a configuração a põe.</summary>
/// <param name="ProcessoSeletivoId">O processo da chamada.</param>
/// <param name="ChamadaId">A chamada a que o cadastro pertence.</param>
/// <param name="BancaId">A banca que avalia.</param>
/// <param name="TipoFaseOrigemId">O tipo da fase da banca, o mesmo em todas as versões.</param>
/// <param name="EtapaId">A etapa da banca; nula quando a banca é da fase, sem etapa.</param>
internal sealed record BancaNaChamada(Guid ProcessoSeletivoId, Guid ChamadaId, Guid BancaId, Guid TipoFaseOrigemId, Guid? EtapaId);

/// <summary>
/// Diz se já saiu, para a chamada, algum resultado da etapa ou da fase da banca, preliminar ou definitivo. Vale a publicação feita para a
/// banca, a feita para a chamada inteira e a feita sem chamada: o resultado que já saiu para o processo não se altera em chamada alguma.
/// O edital declara as bancas que publicam, e para a que a unidade cadastrou vale a publicação da origem dela.
/// </summary>
/// <remarks>
/// Quem grava lê depois de travar o processo, para que nenhuma publicação aconteça entre a resposta e a gravação. A consulta que só
/// avisa lê sem bloqueio.
/// </remarks>
public sealed class ResultadoPublicadoDaChamada(LeituraDosCiclosDosItens leituraDosCiclos)
{
    /// <summary>Falha quando os ciclos não podem ser lidos: nunca se responde "não publicado" por não ter conseguido ler.</summary>
    internal async Task<Result<bool>> VerificarAsync(BancaNaChamada banca, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);

        Result<IReadOnlySet<Guid>> publicadas = await PublicadasAsync(banca, [banca.ChamadaId], vigente, cancellationToken)
            .ConfigureAwait(false);
        return publicadas.IsFailure
            ? Result<bool>.Failure(publicadas.Error!)
            : Result<bool>.Success(publicadas.Value!.Count > 0);
    }

    /// <summary>As chamadas, dentre as informadas, com resultado publicado nesta banca. Os ciclos se leem uma vez para todas.</summary>
    internal async Task<Result<IReadOnlySet<Guid>>> PublicadasAsync(BancaNaChamada banca, IReadOnlyCollection<Guid> chamadaIds,
        ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        ArgumentNullException.ThrowIfNull(chamadaIds);
        ArgumentNullException.ThrowIfNull(vigente);

        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos
            .LerAsync(banca.ProcessoSeletivoId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);

        BancaNaChamada doEdital = banca with { BancaId = vigente.BancasDaUnidade.DeclaradaNoEdital(banca.BancaId) };
        return ciclos.IsFailure
            ? Result<IReadOnlySet<Guid>>.Failure(ciclos.Error!)
            : Result<IReadOnlySet<Guid>>.Success(chamadaIds
                .Where(chamadaId => Ocorrencias(doEdital with { ChamadaId = chamadaId }, vigente.Configuracao)
                    .Any(ocorrencia => ciclos.Value!.CicloVigenteDe(ocorrencia).EstaPublicado))
                .ToHashSet());
    }

    private static IEnumerable<OcorrenciaDaPublicacao> Ocorrencias(BancaNaChamada banca, ConfiguracaoPublicada configuracao) =>
        ItensDeResultado(banca, configuracao).SelectMany(item => new OcorrenciaDaPublicacao[]
        {
            new(item.Chave, banca.ChamadaId, banca.BancaId),
            new(item.Chave, banca.ChamadaId, BancaId: null),
            OcorrenciaDaPublicacao.DoItem(item.Chave),
        });

    // Só o ato que não é resultado fica sem papel no ciclo recursal.
    private static IEnumerable<IdentidadeDoItemDoEdital> ItensDeResultado(BancaNaChamada banca, ConfiguracaoPublicada configuracao)
    {
        IEnumerable<IdentidadeDoItemDoEdital> daFase = configuracao.Cronograma.CronogramaFases
            .Where(fase => fase.TipoFaseOrigemId == banca.TipoFaseOrigemId)
            .SelectMany(static fase => fase.Produtos.Where(static produto => produto.Papel is not null)
                .Select(produto => IdentidadeDoItemDoEdital.DaFase(fase, produto)));
        IEnumerable<IdentidadeDoItemDoEdital> daEtapa = configuracao.Avaliacao.Etapas
            .Where(etapa => etapa.Id == banca.EtapaId)
            .SelectMany(static etapa => etapa.Produtos.Where(static produto => produto.Papel is not null)
                .Select(produto => IdentidadeDoItemDoEdital.DaEtapa(etapa, produto)));

        return daFase.Concat(daEtapa);
    }
}
