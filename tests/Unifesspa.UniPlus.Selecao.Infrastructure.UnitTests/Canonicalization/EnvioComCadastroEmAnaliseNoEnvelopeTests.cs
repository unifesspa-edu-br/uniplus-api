namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EnvioComCadastroEmAnaliseNoEnvelopeTests
{
    private const string Chave = EnvioComCadastroEmAnaliseNoEnvelope.Chave;

    [Theory]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    [InlineData("0.0.62")]
    public void Chaves_VersaoComDeclaracao_ExigeAChave(string versao)
    {
        EnvioComCadastroEmAnaliseNoEnvelope.Chaves(versao).Should().Equal(Chave);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData(false)]
    public void Formulario_DeclaracaoDeEnvio_FazIdaEVolta(bool? valor)
    {
        JsonObject escrito = EscreverFormulario(valor);
        JsonObject documento = JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(new JsonObject { ["formularios"] = new JsonArray(escrito.DeepClone()) }))!.AsObject();
        LeitorEnvelope leitor = new();

        (IReadOnlyList<FormularioProcesso> lidos, _) = LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);

        escrito.ContainsKey(Chave).Should().BeTrue();
        (escrito[Chave]?.GetValue<bool>()).Should().Be(valor);
        leitor.Falhou.Should().BeFalse(leitor.Falhou ? leitor.Erro.Message : null);
        lidos.Single().PermiteEnviarComOCadastroEmAnalise.Should().Be(valor);
    }

    private static JsonObject EscreverFormulario(bool? valor)
    {
        ProcessoSeletivo processo = ExemploDeConfiguracao.Entrada().Processo;
        PaginaDoFormulario pagina = PaginaDoFormulario.Criar(
            new PaginaEstrutura("REVISAO", 0, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão", null, null).Value!;
        processo.DefinirFormulario(new FormularioDeclarado(CodigoDoFormulario.Criar("INSCRICAO").Value!, null, true),
            null, [pagina], null, new(null, null), CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
        FormularioProcesso formulario = processo.Formularios[0];
        formulario.DeclararEnvioComOCadastroEmAnalise(valor);
        return SerializacaoDosFormularios.SerializarFormularios(processo).OfType<JsonObject>()
            .Single(item => item["codigo"]!.GetValue<string>() == formulario.Codigo.Valor);
    }

    [Theory]
    [InlineData("texto")]
    [InlineData(1)]
    public void Versao0060_TipoInvalido_EhEnvelopeMalformado(object valor)
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario[Chave] = valor is string texto ? JsonValue.Create(texto) : JsonValue.Create((int)valor);
        LeitorEnvelope leitor = new();

        LeituraDosFormularios.LerFormularios(leitor, FormularioComTermosNoEnvelope.Documento(formulario), FormulariosDoDocumentoDeTeste.SemFases);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Chave);
    }

    [Fact]
    public void Versao0060_ChaveAusente_EhEnvelopeMalformado()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario.Remove(Chave);
        LeitorEnvelope leitor = new();

        LeituraDosFormularios.LerFormularios(leitor, FormularioComTermosNoEnvelope.Documento(formulario), FormulariosDoDocumentoDeTeste.SemFases);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Chave).And.Contain("está ausente");
    }

    [Fact]
    public void Versao0059_ChavePresente_EhEnvelopeMalformado()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario.Remove("etapaProdutoraChave");
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDosFormularios.LerFormularios(leitor, FormularioComTermosNoEnvelope.Documento(formulario), FormulariosDoDocumentoDeTeste.SemFases);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void Versao0059_ChaveAusente_LeComoNaoDeclarada()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario.Remove("etapaProdutoraChave");
        formulario.Remove(Chave);
        LeitorEnvelope leitor = new("0.0.59");

        (IReadOnlyList<FormularioProcesso> lidos, _) = LeituraDosFormularios.LerFormularios(
            leitor, FormularioComTermosNoEnvelope.Documento(formulario), FormulariosDoDocumentoDeTeste.SemFases);

        leitor.Falhou.Should().BeFalse(leitor.Falhou ? leitor.Erro.Message : null);
        lidos.Single().PermiteEnviarComOCadastroEmAnalise.Should().BeNull();
    }
}
