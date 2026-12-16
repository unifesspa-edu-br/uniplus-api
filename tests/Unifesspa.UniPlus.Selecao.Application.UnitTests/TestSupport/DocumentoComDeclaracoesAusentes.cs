namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class DocumentoComDeclaracoesAusentes
{
    public const string Conteudo = """
        {"formato":"uniplus.selecao.configuracao","versaoFormato":1,
         "identificacao":{"nome":"Seleção fictícia","tipoProcessoCodigo":"SISU","unidadeAdministradoraCodigo":"CEPS","origemCandidatos":"IMPORTACAO_EXTERNA","localidadeCodigoIbge":"1504208","identificadorLegivel":"selecao-teste"},
         "cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"RESULTADO_FINAL","inicio":"2027-01-10T03:00:00Z","fim":"2027-01-20T03:00:00Z","bancasRequeridas":[
          {"chave":"primeira","tipoBancaCodigo":"BANCA_ENTREVISTA"},
          {"chave":"segunda","tipoBancaCodigo":"BANCA_ENTREVISTA","modalidadesDaConvocacao":[]}]}]},
         "etapas":[{"chave":"etapa","nome":"Prova","tipoEtapaCodigo":"PROVA","faseChave":"fase","carater":"CLASSIFICATORIA","peso":1,"notaMaxima":10,"formaDeAvaliacao":"OBJETIVA"}]}
        """;

    public static void Configurar(CenarioDoRascunho cenario)
    {
        cenario.GeoConhece("1504208", "Marabá");
        cenario.Tipos.ObterAtivoPorCodigoAsync("SISU", Arg.Any<CancellationToken>()).Returns(new TipoProcessoView(Guid.CreateVersion7(), "SISU", "Seleção", null));
        cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "RESULTADO_FINAL", "Resultado", null, false, false, null, false, false, false, "NO_EDITAL")]);
        cenario.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, [])]);
        cenario.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoEtapaView(Guid.CreateVersion7(), "PROVA", "Prova", null, new AvaliacaoDasEtapasView(true, true, false, false, []))]);
    }
}
