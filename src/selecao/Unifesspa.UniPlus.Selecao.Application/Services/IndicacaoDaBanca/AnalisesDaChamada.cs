namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Uma análise e a fase ou etapa em que ela acontece.</summary>
internal sealed record AnaliseNoLugar(LugarQueRecebeConvocados Lugar, AnaliseComBancas Analise)
{
    /// <summary>A primeira banca que o edital declara identifica a análise.</summary>
    internal Guid Id => Analise.PrimeiraBancaId;

    internal bool Atende(string modalidade) =>
        Lugar.DaModalidade(modalidade).ComBanca.Any(daModalidade => daModalidade.PrimeiraBancaId == Id);

    internal AnaliseDevida ComoDevida() => new(Lugar.FaseId, Lugar.EtapaId, Id, Analise.Bancas);
}

/// <summary>As análises da fase da chamada, na versão do edital que a chamada fixou.</summary>
internal sealed record AnalisesDaChamada(ConfiguracaoVigente Versao, IReadOnlyList<AnaliseNoLugar> Analises)
{
    internal int NumeroDaVersao => Versao.NumeroDaVersao;

    internal AnaliseNoLugar? Com(Guid analiseId) => Analises.FirstOrDefault(analise => analise.Id == analiseId);
}
