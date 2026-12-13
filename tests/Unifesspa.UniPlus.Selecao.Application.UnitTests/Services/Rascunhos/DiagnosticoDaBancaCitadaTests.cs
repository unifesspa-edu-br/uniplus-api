namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

/// <summary>A banca que a publicação prevista cita e o documento não declara é pendência do rascunho, apontada no campo da chave.</summary>
public sealed class DiagnosticoDaBancaCitadaTests
{
    private const string ChaveInexistente = "DocumentoDaConfiguracao.ChaveInexistente";

    private readonly CenarioDoRascunho _cenario = new();

    public DiagnosticoDaBancaCitadaTests()
    {
        _cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
    }

    private static string Documento(string chaveDaBanca) => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [ { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO",
            "publicacoesPrevistas": [ { "atoCodigo": "COMUNICADO", "bancaResponsavelChave": "{{chaveDaBanca}}" } ] } ] },
          {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    [Fact(DisplayName = "A banca citada que o documento não declara aparece no diagnóstico, apontando a chave da publicação")]
    public async Task BancaCitadaInexistente_ApontaAChaveNoDiagnostico()
    {
        IReadOnlyList<FieldError> causas = await _cenario.DiagnosticarOSalvamentoAsync(Documento("banca-que-nao-existe"));

        causas.Should().ContainSingle(causa => causa.Error.Code == ChaveInexistente)
            .Which.Field.Should().Be("/cronograma/fases/0/publicacoesPrevistas/0/bancaResponsavelChave");
    }
}
