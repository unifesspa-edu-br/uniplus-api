namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class NumeroDaCinNoRascunhoTests
{
    [Fact]
    public async Task Salvar_CinComNumeroInvalido_GravaCpfDaConta()
    {
        SalvarRespostaDeTeste cenario = Cenario();
        Result<InscricaoDto> resultado = await cenario.SalvarAsync(Pedido("mal formado"));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Inscricao.Formulario.Preenchimento.Respostas["CIN_NUMERO"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
    }

    [Fact]
    public async Task Salvar_DuasRecusasComCin_MantemOrdemDasRecusas()
    {
        SalvarRespostaDeTeste cenario = Cenario();
        Dictionary<string, JsonElement> respostas = Respostas("mal formado");
        respostas["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor);
        respostas["NOME"] = JsonSerializer.SerializeToElement("Outra pessoa");
        Result<InscricaoDto> resultado = await cenario.SalvarAsync(new InscricaoRequest(null, respostas, null, null));
        resultado.Errors.Select(static e => e.Field).Should().Equal("CPF", "NOME");
    }

    [Fact]
    public async Task Enviar_CinComNumeroInvalido_GravaCpfDaConta()
    {
        Dictionary<string, JsonElement> respostas = Respostas("mal formado");
        respostas["CIN_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("SSP");
        respostas["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("SSP");
        respostas["DOCUMENTO_IDENTIFICACAO_UF"] = JsonSerializer.SerializeToElement("PA");
        respostas["DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01");
        respostas["CIN_VALIDADE_INDETERMINADA"] = JsonSerializer.SerializeToElement(true);
        (Result<ReciboDaInscricaoDto> resultado, Inscricao inscricao) = await new FormularioASubmeterDeTeste([], null).SubmeterAsync(respostas);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        inscricao.Formulario.Preenchimento.Respostas["CIN_NUMERO"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
    }

    private static SalvarRespostaDeTeste Cenario()
    {
        DadoColetado item = DadoColetadoDeTeste.Coletando("APELIDO", 0).ComRotulo("Apelido").DeTexto("LIVRE").Construir();
        return SalvarRespostaDeTeste.ComItem(item);
    }

    private static InscricaoRequest Pedido(string numero) => new(null, Respostas(numero), null, null);

    private static Dictionary<string, JsonElement> Respostas(string numero) => new(StringComparer.Ordinal)
    {
        ["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement("CIN"),
        ["CIN_NUMERO"] = JsonSerializer.SerializeToElement(numero),
    };
}
