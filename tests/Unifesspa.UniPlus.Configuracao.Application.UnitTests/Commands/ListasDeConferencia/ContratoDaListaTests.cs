namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.ListasDeConferencia;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class ContratoDaListaTests
{
    [Fact]
    public void Conferir_DadoComTextoPessoal_NaoExpoeTextoNaRecusa()
    {
        const string texto = "valor-sigiloso-de-teste";
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> condicoes = [[new(texto, "IGUAL", JsonSerializer.SerializeToElement(true))]];
        List<FieldError> erros = ConferenciaDaLista.Conferir("LISTA", "Lista", null, [new("a", "A", condicoes)], [], (true, false));
        JsonSerializer.Serialize(erros).Should().NotContain(texto);
        erros.Should().ContainSingle();
    }

    [Fact]
    public void Serializar_CondicoesOmitidasVaziasEDeclaradas_PreservaOsTresEstados()
    {
        ItemDaListaDto[] itens = [new("a", "A", null), new("b", "B", []),
            new("c", "C", [[new("DADO", "IGUAL", JsonSerializer.SerializeToElement(true))]])];
        ServiceCollection services = new();
        services.AddUniPlusJsonOptions();
        using ServiceProvider provider = services.BuildServiceProvider();
        JsonSerializerOptions options = provider.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(itens, options));
        json.RootElement[0].TryGetProperty("condicoes", out _).Should().BeFalse();
        json.RootElement[1].GetProperty("condicoes").GetArrayLength().Should().Be(0);
        json.RootElement[2].GetProperty("condicoes")[0][0].GetProperty("codigoDoDado").GetString().Should().Be("DADO");
    }
    [Theory]
    [InlineData(FonteValoresDado.UnidadesFederativas, "XX", false)]
    [InlineData(FonteValoresDado.UnidadesFederativas, "PA", true)]
    [InlineData(FonteValoresDado.OpcoesDoProcesso, "OPCAO", true)]
    public void Conferir_DominioDinamico_ConfereOQueOCatalogoConhece(FonteValoresDado fonte, string valor, bool valido)
    {
        DadoCandidato dado = DadosCandidatoDeTeste.Declarado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, fonte);
        ConteudosDeModeloParaTeste.Aprovar(dado);
        IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> condicoes = [[new(dado.Codigo, "IGUAL", JsonSerializer.SerializeToElement(valor))]];
        List<FieldError> erros = ConferenciaDaLista.Conferir("LISTA", "Lista", null, [new("a", "A", condicoes)], [dado], (true, false));
        if (valido) erros.Should().BeEmpty();
        else erros.Should().ContainSingle(e => e.Error.Code == "PredicadoDnf.ValorForaDoDominio");
    }

}
