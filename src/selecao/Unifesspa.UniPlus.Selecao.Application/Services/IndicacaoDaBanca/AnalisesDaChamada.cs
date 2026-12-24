namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma análise e a fase ou etapa em que ela acontece.</summary>
internal sealed record AnaliseNoLugar(LugarQueRecebeConvocados Lugar, AnaliseComBancas Analise)
{
    /// <summary>A primeira banca que o edital declara identifica a análise.</summary>
    internal Guid Id => Analise.PrimeiraBancaId;

    internal bool EhBiopsicossocial => Analise.Tipo.Codigo == TipoDeBanca.AvaliacaoBiopsicossocial;

    internal bool Atende(string modalidade) =>
        Lugar.DaModalidade(modalidade).ComBanca.Any(daModalidade => daModalidade.PrimeiraBancaId == Id);

    internal AnaliseDevida ComoDevida() => new(Lugar.FaseId, Lugar.EtapaId, Id, Analise.Bancas);

    /// <summary>
    /// As bancas da análise, numeradas: primeiro as do edital, na ordem dele, e depois as que a unidade cadastrou, na ordem do cadastro.
    /// </summary>
    internal IEnumerable<BancaDaConvocacaoDto> BancasNumeradas() =>
        Analise.Bancas.Select(static (banca, posicao) => new BancaDaConvocacaoDto(banca.Id, posicao + 1));
}

/// <summary>As análises da fase da chamada, na versão do edital que a chamada fixou.</summary>
internal sealed record AnalisesDaChamada(ConfiguracaoVigente Versao, IReadOnlyList<AnaliseNoLugar> Analises)
{
    internal int NumeroDaVersao => Versao.NumeroDaVersao;

    /// <summary>Todas as análises da fase, como a versão do edital as declara.</summary>
    internal static AnalisesDaChamada Na(ConfiguracaoVigente versao, string faseChave)
    {
        ConfiguracaoPublicada configuracao = versao.Configuracao;
        return new(versao, [.. LugarQueRecebeConvocados.Da(FaseDaChamada.Na(configuracao, faseChave), configuracao)
            .SelectMany(static lugar => lugar.Analises.Select(analise => new AnaliseNoLugar(lugar, analise)))]);
    }

    internal AnaliseNoLugar? Com(Guid analiseId) => Analises.FirstOrDefault(analise => analise.Id == analiseId);
}
