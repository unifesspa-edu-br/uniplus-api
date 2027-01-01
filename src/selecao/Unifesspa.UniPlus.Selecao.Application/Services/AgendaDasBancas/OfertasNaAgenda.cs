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
        Guid processoId, IReadOnlyCollection<Guid> convocacaoIds, bool incluirDeficiencias, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> lidas = await ConvocacoesDoProcessoAsync(processoId, convocacaoIds, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, DadosDaOfertaNaAgenda> ofertas = [];
        List<ConvocacaoNaVersao> naVersao = [];
        foreach (IGrouping<Guid, ConvocacaoView> grupo in lidas.GroupBy(static convocacao => convocacao.VersaoConfiguracaoId))
        {
            ConfiguracaoVigente versao = await VersaoAsync(processoId, grupo.Key, cancellationToken).ConfigureAwait(false);
            foreach (ConvocacaoView convocacao in grupo)
            {
                ofertas.Add(convocacao.Id, DadosDaOfertaNaAgenda.De(versao, convocacao));
                if (incluirDeficiencias) naVersao.Add(new(convocacao, versao));
            }
        }
        if (incluirDeficiencias) await IncluirDeficienciasAsync(ofertas, naVersao, cancellationToken).ConfigureAwait(false);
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

    private async Task IncluirDeficienciasAsync(Dictionary<Guid, DadosDaOfertaNaAgenda> ofertas,
        List<ConvocacaoNaVersao> convocacoes, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>> deficiencias =
            await pessoas.DeficienciasAsync(convocacoes, cancellationToken).ConfigureAwait(false);
        foreach (ConvocacaoNaVersao item in convocacoes)
            ofertas[item.Convocacao.Id] = ofertas[item.Convocacao.Id] with
            { Deficiencias = deficiencias[item.Convocacao.Id] };
    }
}

internal sealed record DadosDaOfertaNaAgenda(string Curso, string Cidade)
{
    internal ModalidadeNaAnaliseDto? Modalidade { get; init; }
    internal IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>? Deficiencias { get; init; }
    internal static DadosDaOfertaNaAgenda De(ConfiguracaoVigente versao, ConvocacaoView convocacao)
    {
        CopiaDaOfertaDeCurso oferta = OfertaDaConvocacao.Obter(versao, convocacao);
        GrupoDeVagasDeOrigemView grupo = convocacao.GrupoDeVagasDeOrigem;
        ModalidadeSelecionada modalidade = versao.Configuracao.Vagas.DistribuicaoVagas
            .First(item => item.OfertaCursoOrigemId == grupo.OfertaCursoId).Modalidades
            .First(item => item.Codigo == grupo.ModalidadeCodigo);
        return new(oferta.CursoNome, oferta.CidadeDoLocalDeOferta) { Modalidade = new(modalidade.Codigo, modalidade.Nome) };
    }
    public override string ToString() => nameof(DadosDaOfertaNaAgenda);
}
