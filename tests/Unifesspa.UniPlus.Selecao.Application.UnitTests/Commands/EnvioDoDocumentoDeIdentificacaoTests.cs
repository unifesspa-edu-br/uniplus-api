namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

public sealed class EnvioDoDocumentoDeIdentificacaoTests
{
    [Theory]
    [InlineData("RG", "RG_NUMERO")]
    [InlineData("CIN", "CIN_ORGAO_EMISSOR")]
    public async Task Submeter_DocumentoComESemDadoExigido_AceitaERecusa(string documento, string dadoExigido)
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        InscricaoRequest pedido = PedidoComDocumento(cenario, documento);
        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(pedido);
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        CenarioDoEnvioDeTeste cenarioIncompleto = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        InscricaoRequest incompleto = PedidoComDocumento(cenarioIncompleto, documento);
        Dictionary<string, JsonElement> respostas = new(incompleto.Respostas!, StringComparer.Ordinal);
        respostas.Remove(dadoExigido);
        Result<ReciboDaInscricaoDto> recusa = await cenarioIncompleto.SubmeterAsync(incompleto with { Respostas = respostas });
        recusa.IsSuccess.Should().BeFalse();
        recusa.Errors.Should().Contain(e => e.Field == dadoExigido && e.Error.Code == InscricaoErrorCodes.ItemObrigatorioAusente);
    }

    [Theory]
    [InlineData("1966-01-16", null, "CIN_DATA_VALIDADE")]
    [InlineData("1966-01-15", false, null)]
    [InlineData("1966-01-15", true, "CIN_DATA_VALIDADE")]
    [InlineData(null, null, "DATA_NASCIMENTO")]
    public async Task Submeter_ValidadeDaCin_DependeDaIdadeNoEnvio(string? nascimento, bool? temValidade, string? obrigatorio)
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        InscricaoRequest pedido = PedidoComDocumento(cenario, "CIN");
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal);
        respostas.Remove("CIN_DATA_VALIDADE");
        if (nascimento is null) respostas.Remove("DATA_NASCIMENTO");
        else respostas["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento);
        if (temValidade.HasValue) respostas["CIN_TEM_DATA_DE_VALIDADE"] = JsonSerializer.SerializeToElement(temValidade.Value);
        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(pedido with { Respostas = respostas });
        if (obrigatorio is null) resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => e.Error.Code)));
        else resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((obrigatorio, InscricaoErrorCodes.ItemObrigatorioAusente));
    }

    [Fact]
    public async Task Submeter_VersaoAnteriorSemIdade_NaoGravaDerivado()
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao, VersaoTermoEscolhida termo) = MontarVersaoComItemObrigatorioETermo();
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, (versao, VersaoSemIdade(configuracao), termo));
        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync();
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
        cenario.Inscricao.Formulario.Derivados.Should().NotContainKey("IDADE_NA_DATA_DO_ENVIO");
        cenario.Inscricao.Formulario.DatasDeReferenciaDosDerivados.Should().NotContainKey("IDADE_NA_DATA_DO_ENVIO");
    }

    private static ConfiguracaoPublicada VersaoSemIdade(ConfiguracaoPublicada original)
    {
        ColetaDeclarada anterior = original.Coleta;
        ColetaDeclarada coleta = new([.. anterior.Campos.Where(static c => c.DadoCodigo is not ("CIN_TEM_DATA_DE_VALIDADE" or "CIN_DATA_VALIDADE"))],
            anterior.GruposColetados, anterior.Formularios, anterior.TermosExigidos, anterior.OpcoesDeclaradas, anterior.RegrasDerivacao, anterior.ReferenciaTemporalDados);
        return new ConfiguracaoPublicada(original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel)
        { DatasDeReferenciaDosDados = original.DatasDeReferenciaDosDados };
    }

    [Fact]
    public async Task Submeter_Cnh_RecusaRespostaInvalida()
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        Dictionary<string, JsonElement> respostas = new(cenario.Pedido.Respostas!, StringComparer.Ordinal)
        {
            ["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement("CNH"),
        };
        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(cenario.Pedido with { Respostas = respostas });
        resultado.Errors.Should().Contain(e => e.Field == "DOCUMENTO_IDENTIFICACAO" && e.Error.Code == InscricaoErrorCodes.RespostaInvalida);
    }

    [Fact]
    public async Task Submeter_OrgaoEmissorDaListaSemNome_Aceita()
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        InscricaoRequest pedido = PedidoComDocumento(cenario, "CIN");
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal);
        respostas["CIN_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("SSP");
        respostas.Remove("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR");

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(pedido with { Respostas = respostas });

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
    }

    [Fact]
    public async Task Submeter_OutroOrgaoEmissorSemNome_RecusaSomenteONomeObrigatorio()
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        InscricaoRequest pedido = PedidoComDocumento(cenario, "CIN");
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal);
        respostas.Remove("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR");

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(pedido with { Respostas = respostas });

        resultado.IsSuccess.Should().BeFalse();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", InscricaoErrorCodes.ItemObrigatorioAusente));
    }

    private static InscricaoRequest PedidoComDocumento(CenarioDoEnvioDeTeste cenario, string documento)
    {
        InscricaoRequest pedido = cenario.Pedido;
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal);
        if (documento != "RG") foreach (string chave in new[] { "RG_NUMERO", "RG_ORGAO_EMISSOR", "RG_UF", "RG_DATA_EMISSAO" }) respostas.Remove(chave);
        respostas["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement(documento);
        if (documento != "RG") PreencherOutroDocumento(respostas, documento);
        return pedido with { Respostas = respostas };
    }

    private static void PreencherOutroDocumento(Dictionary<string, JsonElement> respostas, string documento)
    {
        respostas[$"{documento}_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("OUTRO");
        respostas["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("Órgão fictício");
        respostas["DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01");
        respostas["DOCUMENTO_IDENTIFICACAO_UF"] = JsonSerializer.SerializeToElement("PA");
        respostas["CIN_DATA_VALIDADE"] = JsonSerializer.SerializeToElement("2040-01-01");
    }
}
