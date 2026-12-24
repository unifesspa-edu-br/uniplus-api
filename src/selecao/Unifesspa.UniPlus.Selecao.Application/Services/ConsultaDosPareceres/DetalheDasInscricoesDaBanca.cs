namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Completa as inscrições de uma página com os cursos, as causas por extenso e o parecer.</summary>
internal sealed class DetalheDasInscricoesDaBanca(ILeitorDoCalculoDasInscricoes calculos, IPareceresDaClassificacaoRepository pareceres,
    IMotivoDeDecisaoDoProcessoRepository motivos, ConfiguracaoVigenteDoProcesso configuracoes)
{
    /// <param name="bancaId">A banca que consulta: só ela relê o texto dos pareceres que deu.</param>
    internal async Task<IReadOnlyList<InscricaoComParecerDto>> DetalharAsync(
        CalculoDaClassificacao calculo, IReadOnlyList<LinhaDoParecer> linhas, Guid bancaId, CancellationToken ct)
    {
        if (linhas.Count == 0) return [];
        Guid[] ids = [.. linhas.Select(static linha => linha.InscricaoId)];
        ConfiguracaoVigente edital = await EditalDoCalculoAsync(calculo, ct).ConfigureAwait(false);
        ILookup<Guid, CursoDaInscricaoAvaliadaDto> cursos = await CursosAsync(calculo, ids, edital.Configuracao, ct).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ParecerVigente> vigentes = await pareceres.ObterVigentesAsync(
            calculo.OcorrenciaDoItem(), ids, ct).ConfigureAwait(false);
        Dictionary<(Guid VersaoId, Guid MotivoId), MotivoDeDecisaoDoProcesso> escolhidos = await EscolhidosAsync(
            calculo, edital, vigentes.Values.Select(static vigente => vigente.Parecer.VersaoConfiguracaoId), ct).ConfigureAwait(false);
        return [.. linhas.Select(linha => new InscricaoComParecerDto(linha.InscricaoId, linha.NumeroDaInscricao,
            CodigoComRotulo<SentidoDoMotivo>.De(linha.Sentido), linha.Grupo,
            CausasDaEliminacaoNoCalculo.Das(linha.Causas, edital.Configuracao.Avaliacao), [.. cursos[linha.InscricaoId]],
            linha.Parecer is { } situacao ? Parecer(vigentes[linha.InscricaoId].Parecer, situacao, escolhidos, bancaId) : null))];
    }

    /// <summary>O edital que o cálculo leu, e não o atual: as posições das regras e os nomes dos cursos são os dele.</summary>
    internal Task<ConfiguracaoVigente> EditalDoCalculoAsync(CalculoDaClassificacao calculo, CancellationToken ct) =>
        EditalAsync(calculo.ProcessoSeletivoId, calculo.VersaoConfiguracaoId, ct);

    private async Task<ConfiguracaoVigente> EditalAsync(Guid processoSeletivoId, Guid versaoId, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(processoSeletivoId, versaoId, ct).ConfigureAwait(false);
        return lida.IsSuccess
            ? lida.Value!
            : throw new InvalidOperationException("A versão do edital que o cálculo leu não pôde ser lida.");
    }

    // O mesmo motivo pode ser escolhido de novo, com outra descrição, em outra versão ou em outro lugar: o texto é o da escolha que o parecer usou.
    private async Task<Dictionary<(Guid VersaoId, Guid MotivoId), MotivoDeDecisaoDoProcesso>> EscolhidosAsync(
        CalculoDaClassificacao calculo, ConfiguracaoVigente doCalculo, IEnumerable<Guid> versoesDosPareceres, CancellationToken ct)
    {
        LugarDaDecisao? lugar = LugarDaDecisao.DoItemDoEdital(calculo.ItemDoEdital);
        Dictionary<(Guid, Guid), MotivoDeDecisaoDoProcesso> escolhidos = [];
        foreach (Guid versaoId in versoesDosPareceres.Distinct())
        {
            ConfiguracaoVigente versao = versaoId == doCalculo.VersaoConfiguracaoId
                ? doCalculo
                : await EditalAsync(calculo.ProcessoSeletivoId, versaoId, ct).ConfigureAwait(false);
            IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await motivos.ListarDaVersaoPublicadaAsync(
                calculo.ProcessoSeletivoId, versao.NumeroDaVersao, ct).ConfigureAwait(false) ?? [];
            foreach (MotivoDeDecisaoDoProcesso motivo in daVersao.Where(m => m.Tipo == TipoMotivoDeDecisao.Classificacao && m.Lugar == lugar))
                escolhidos[(versaoId, motivo.MotivoDeDecisaoOrigemId)] = motivo;
        }
        return escolhidos;
    }

    private async Task<ILookup<Guid, CursoDaInscricaoAvaliadaDto>> CursosAsync(
        CalculoDaClassificacao calculo, Guid[] ids, ConfiguracaoPublicada edital, CancellationToken ct)
    {
        IReadOnlyDictionary<Guid, string> nomes = NomesDosCursosDoProcesso.De(edital.Vagas);
        CalculoDaClassificacao comParticipacoes = await calculos.LerAsync(calculo.ProcessoSeletivoId, calculo.Id, ids, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("O cálculo lido no mesmo instante não foi encontrado.");
        return comParticipacoes.Ofertas.SelectMany(static oferta => oferta.Participacoes).OrderBy(static participacao => participacao.NumeroDaOpcao)
            .ToLookup(static participacao => participacao.InscricaoId, participacao => new CursoDaInscricaoAvaliadaDto(participacao.NumeroDaOpcao,
                nomes[participacao.OfertaCursoOrigemId], participacao.Situacao == SituacaoDaParticipacao.Eliminada));
    }

    private static ParecerDaInscricaoAvaliadaDto Parecer(ParecerDaClassificacao parecer, SituacaoDoParecerNoCalculo situacao,
        Dictionary<(Guid VersaoId, Guid MotivoId), MotivoDeDecisaoDoProcesso> escolhidos, Guid bancaId) => new(
            parecer.Id, CodigoComRotulo<SituacaoDoParecerNoCalculo>.De(situacao),
            situacao == SituacaoDoParecerNoCalculo.Vale ? null : CodigoComRotulo<MotivoDeOParecerNaoValer>.De(MotivoDeOParecerNaoValer.CalculoRefeito),
            Motivo(escolhidos[(parecer.VersaoConfiguracaoId, parecer.MotivoId)]),
            [.. parecer.ItensDescumpridos.OrderBy(static descumprido => descumprido.Ordem).Select(static descumprido => descumprido.Item)],
            parecer.TextoComplementar is not null && parecer.BancaId == bancaId, parecer.DecididoEm, parecer.DecididoPorNome);

    internal static MotivoDoParecerDto Motivo(MotivoDeDecisaoDoProcesso motivo) => new(
        motivo.MotivoDeDecisaoOrigemId, motivo.Codigo.Valor, motivo.Descricao, CodigoComRotulo<SentidoDoMotivo>.De(motivo.Sentido));
}
