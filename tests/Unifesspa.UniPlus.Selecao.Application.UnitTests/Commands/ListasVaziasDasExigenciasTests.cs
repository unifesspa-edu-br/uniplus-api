namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDosDocumentosExigidos;

public sealed class ListasVaziasDasExigenciasTests
{
    [Theory]
    [InlineData("COR_RACA", "ALGUM_DE", true)]
    [InlineData("COR_RACA", "NENHUM_DE", false)]
    [InlineData("SEXO", "ALGUM_DE", false)]
    public async Task Definir_ListaGravadaOuAlterada_ConfereDadoEOperador(string dado, string operador, bool aceita)
    {
        CenarioDaExigencia cenario = Cenario();
        GravarCondicao(cenario);
        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, dado, operador, "[]")));
        if (aceita) resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        else RecusaDaLista(resultado);
    }

    [Fact]
    public async Task Definir_ListaNova_RecusaNoValor()
    {
        CenarioDaExigencia cenario = Cenario();
        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "COR_RACA", "ALGUM_DE", "[]")));
        RecusaDaLista(resultado);
    }

    private static void RecusaDaLista(Result resultado)
    {
        resultado.Errors.Should().ContainSingle(erro => erro.Error.Message.EndsWith("Informe ao menos um valor.", StringComparison.Ordinal))
            .Which.Field.Should().Be("regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].valor");
    }

    private static CenarioDaExigencia Cenario()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([]);
        cenario.Processo.DefinirItens([
            DadoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir(),
            DadoColetadoDeTeste.Coletando("SEXO", 1).DoTipo(TipoDeCampo.EscolhaUnica).Construir(),
        ]).IsSuccess.Should().BeTrue();
        return cenario;
    }

    private static void GravarCondicao(CenarioDaExigencia cenario)
    {
        CondicaoGatilho condicao = CondicaoGatilho.Criar(0, "COR_RACA", Operador.AlgumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!;
        DocumentoExigido documento = DocumentoExigidoDeTeste.Novo().NaFase(cenario.Fase.Id).ComTipoDeOrigem(cenario.TipoDocumentoId)
            .NoFormulario(CodigoDoFormulario.Criar(CodigoDoFormularioDaExigencia).Value!).Condicional([condicao]).Criar().Value!;
        cenario.Processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]).IsSuccess.Should().BeTrue();
    }
}
