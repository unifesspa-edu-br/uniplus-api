namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ApoioDoFormularioApresentado;

/// <summary>A exigência que usa o arquivo de outra é apresentada com os formatos da exigência em que o arquivo é enviado.</summary>
public sealed class ObterFormularioApresentadoEnvioUnicoTests
{
    private const string Codigo = "HABILITACAO";

    private const string Fase = "0199a000-0000-7000-8000-0000000000f2";

    private const string Envio = "ex_historico";

    [Fact]
    public async Task Handle_ExigenciaQueUsaOArquivoDeOutra_MostraOsFormatosDaExigenciaDeEnvio()
    {
        Result<FormularioApresentadoDoProcessoDto> resultado = await ApresentarAsync(
            Exigencia("Escola pública", "ex_escola_publica", "PDF", $"\"exigenciaDeEnvioChave\": \"{Envio}\","),
            Exigencia("Histórico escolar", Envio, "JPEG", "\"exigenciaDeEnvioChave\": null,"));

        resultado.Value!.ComprovacaoDocumental!.Select(static e => (e.Rotulo, e.Formatos.Lista!.Single().Codigo)).Should().Equal(
            [("Escola pública", "JPEG"), ("Histórico escolar", "JPEG")]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"exigenciaDeEnvioChave\": null,")]
    public async Task Handle_ExigenciaSemVinculo_MostraOsPropriosFormatos(string vinculo)
    {
        Result<FormularioApresentadoDoProcessoDto> resultado = await ApresentarAsync(
            Exigencia("Escola pública", "ex_escola_publica", "PDF", vinculo), Exigencia("Histórico escolar", Envio, "JPEG", vinculo));

        resultado.Value!.ComprovacaoDocumental!.Select(static e => e.Formatos.Lista!.Single().Codigo).Should().Equal("PDF", "JPEG");
    }

    [Theory]
    [InlineData("\"ex_que_nao_existe\"")]
    [InlineData("7")]
    public async Task Handle_VinculoComExigenciaInexistenteOuMalformado_Recusa(string indicada)
    {
        Result<FormularioApresentadoDoProcessoDto> resultado = await ApresentarAsync(
            Exigencia("Escola pública", "ex_escola_publica", "PDF", $"\"exigenciaDeEnvioChave\": {indicada},"));

        resultado.Error!.Code.Should().Be("CertamePublicado.EnvelopeInesperado");
    }

    private static Task<Result<FormularioApresentadoDoProcessoDto>> ApresentarAsync(params string[] exigencias) =>
        HandleAsync(
            Guid.CreateVersion7(),
            $$"""{"documentosExigidos": {"datasDeReferenciaDosDados": [], "exigencias": [ {{string.Join(',', exigencias)}} ] } }""",
            EnvelopeCom(Formulario(Codigo, Guid.Parse(Fase), comComprovacao: true)),
            Codigo);

    private static string Exigencia(string nome, string chave, string formato, string vinculo) => $$"""
        {"chave": "{{chave}}", {{vinculo}} "tipoDocumentoNome": "{{nome}}", "aplicabilidade": "GERAL", "obrigatorio": true,
         "exigidoNaFaseId": "{{Fase}}", "formularioCodigo": "{{Codigo}}", "prazoDeEmissao": null, "validade": null, "modelo": null,
         "formatosPermitidos": {"qualquer": false, "lista": [ {"formato": "{{formato}}"} ] } }
        """;
}
