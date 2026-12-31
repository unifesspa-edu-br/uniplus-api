namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Lê as ofertas congeladas nas chamadas das convocações exibidas.</summary>
public sealed class OfertasNaAgenda(IConvocacaoReader convocacoes, ConfiguracaoVigenteDoProcesso configuracoes, DadosDasPessoasNaAnalise pessoas)
{
    internal async Task<IReadOnlyDictionary<Guid, DadosDaOfertaNaAgenda>> LerAsync(
        Guid processoId, IReadOnlyCollection<Guid> convocacaoIds, bool incluirSensiveis, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> lidas = await ConvocacoesDoProcessoAsync(processoId, convocacaoIds, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, DadosDaOfertaNaAgenda> ofertas = [];
        List<ConvocacaoNaVersao> naVersao = [];
        foreach (IGrouping<Guid, ConvocacaoView> grupo in lidas.GroupBy(static convocacao => convocacao.VersaoConfiguracaoId))
        {
            ConfiguracaoVigente versao = await VersaoAsync(processoId, grupo.Key, cancellationToken).ConfigureAwait(false);
            foreach (ConvocacaoView convocacao in grupo)
            {
                ofertas.Add(convocacao.Id, DadosDaOfertaNaAgenda.De(OfertaDaConvocacao.Obter(versao, convocacao)));
                if (incluirSensiveis) naVersao.Add(new(convocacao, versao));
            }
        }
        if (incluirSensiveis) await IncluirSensiveisAsync(ofertas, naVersao, cancellationToken).ConfigureAwait(false);
        return ofertas;
    }

    private async Task<IReadOnlyList<ConvocacaoView>> ConvocacoesDoProcessoAsync(
        Guid processoId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> lidas = await convocacoes.PorIdsAsync(ids, cancellationToken).ConfigureAwait(false);
        return lidas.Any(convocacao => convocacao.ProcessoSeletivoId != processoId)
            ? throw new InvalidOperationException("A convocação não pertence ao processo informado.") : lidas;
    }

    private async Task<ConfiguracaoVigente> VersaoAsync(Guid processoId, Guid versaoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(processoId, versaoId, cancellationToken).ConfigureAwait(false);
        return versao.IsSuccess ? versao.Value!
            : throw new InvalidOperationException($"Não foi possível ler a versão da chamada ({versao.Error!.Code}).");
    }

    private async Task IncluirSensiveisAsync(Dictionary<Guid, DadosDaOfertaNaAgenda> ofertas,
        List<ConvocacaoNaVersao> convocacoes, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>> deficiencias =
            await pessoas.DeficienciasAsync(convocacoes, cancellationToken).ConfigureAwait(false);
        foreach (ConvocacaoNaVersao item in convocacoes)
        {
            GrupoDeVagasDeOrigemView grupo = item.Convocacao.GrupoDeVagasDeOrigem;
            ModalidadeSelecionada modalidade = item.Versao.Configuracao.Vagas.DistribuicaoVagas
                .First(oferta => oferta.OfertaCursoOrigemId == grupo.OfertaCursoId).Modalidades
                .First(valor => valor.Codigo == grupo.ModalidadeCodigo);
            ofertas[item.Convocacao.Id] = ofertas[item.Convocacao.Id] with
            { Modalidade = new(modalidade.Codigo, modalidade.Nome), Deficiencias = deficiencias[item.Convocacao.Id] };
        }
    }
}

internal sealed record DadosDaOfertaNaAgenda(string Curso, string Cidade)
{
    internal ModalidadeNaAnaliseDto? Modalidade { get; init; }
    internal IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>? Deficiencias { get; init; }
    internal static DadosDaOfertaNaAgenda De(CopiaDaOfertaDeCurso oferta) => new(oferta.CursoNome, oferta.CidadeDoLocalDeOferta);
    public override string ToString() => nameof(DadosDaOfertaNaAgenda);
}
