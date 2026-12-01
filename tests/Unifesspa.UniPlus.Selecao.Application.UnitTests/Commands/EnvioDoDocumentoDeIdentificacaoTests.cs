namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

public sealed class EnvioDoDocumentoDeIdentificacaoTests
{
    [Theory]
    [InlineData("RG", "RG_NUMERO")]
    [InlineData("CIN", "CIN_VALIDADE_INDETERMINADA")]
    [InlineData("CNH", "DOCUMENTO_IDENTIFICACAO_NUMERO")]
    [InlineData("CARTEIRA_DE_TRABALHO", "DOCUMENTO_IDENTIFICACAO_NUMERO")]
    [InlineData("CARTEIRA_CONSELHO_PROFISSIONAL", "DOCUMENTO_IDENTIFICACAO_NUMERO")]
    [InlineData("PASSAPORTE", "PASSAPORTE_NUMERO")]
    [InlineData("IDENTIDADE_FUNCIONAL", "DOCUMENTO_IDENTIFICACAO_NUMERO")]
    [InlineData("IDENTIDADE_MILITAR", "DOCUMENTO_IDENTIFICACAO_NUMERO")]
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
    [InlineData("CNH", "DETRAN")]
    [InlineData("PASSAPORTE", "DPF")]
    public async Task Submeter_OrgaoEmissorDaListaSemNome_Aceita(string documento, string orgao)
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        InscricaoRequest pedido = PedidoComDocumento(cenario, documento);
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal);
        respostas[$"{documento}_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement(orgao);
        respostas.Remove("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR");

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(pedido with { Respostas = respostas });

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
    }

    [Fact]
    public async Task Submeter_OutroOrgaoEmissorSemNome_RecusaSomenteONomeObrigatorio()
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        InscricaoRequest pedido = PedidoComDocumento(cenario, "CNH");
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
        if (documento != "IDENTIDADE_FUNCIONAL") respostas[$"{documento}_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("OUTRO");
        respostas["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("Órgão fictício");
        respostas["DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01");
        if (documento != "PASSAPORTE") respostas["DOCUMENTO_IDENTIFICACAO_UF"] = JsonSerializer.SerializeToElement("PA");
        if (documento == "CIN") respostas["CIN_VALIDADE_INDETERMINADA"] = JsonSerializer.SerializeToElement(true);
        else respostas[documento == "PASSAPORTE" ? "PASSAPORTE_NUMERO" : "DOCUMENTO_IDENTIFICACAO_NUMERO"] = JsonSerializer.SerializeToElement("DOC-EXEMPLO");
    }
}
