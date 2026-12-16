namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OrdemDosFormulariosNoEnvelopeTests
{
    [Fact]
    public void SerializarFormularios_SemOrdem_UsaOrdemDosCodigos()
    {
        ProcessoSeletivo processo = Processo();
        Codigos(SerializacaoDosFormularios.SerializarFormularios(processo)).Should().Equal("HABILITACAO", "INSCRICAO");
    }

    [Fact]
    public void SerializarFormularios_OrdemDeclarada_UsaSequenciaInformada()
    {
        ProcessoSeletivo processo = Processo();
        Codigos(SerializacaoDosFormularios.SerializarFormularios(processo, Ordem())).Should().Equal("INSCRICAO", "HABILITACAO");
    }

    [Theory]
    [InlineData("INSCRICAO")]
    [InlineData("INSCRICAO,INSCRICAO")]
    [InlineData("INSCRICAO,OUTRO")]
    [InlineData("INSCRICAO,HABILITACAO,OUTRO")]
    public void SerializarFormularios_OrdemNaoEPermutacao_Lanca(string codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        ProcessoSeletivo processo = Processo();
        CodigoDoFormulario[] ordem = [.. codigos.Split(',').Select(Codigo)];
        Action serializar = () => SerializacaoDosFormularios.SerializarFormularios(processo, ordem);
        serializar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void LerFormularios_Versao0061_PreservaOrdemDeclarada()
    {
        LeitorEnvelope leitor = new("0.0.61");
        (IReadOnlyList<FormularioProcesso> formularios, _) = LeituraDosFormularios.LerFormularios(leitor, Documento("INSCRICAO", "HABILITACAO"), FormulariosDoDocumentoDeTeste.SemFases);
        leitor.Falhou.Should().BeFalse();
        formularios.Select(formulario => formulario.Codigo.Valor).Should().Equal("INSCRICAO", "HABILITACAO");
    }

    [Theory]
    [InlineData("INSCRICAO,INSCRICAO", 1)]
    [InlineData("INSCRICAO,HABILITACAO,INSCRICAO", 2)]
    [InlineData("invalido", 0)]
    public void LerFormularios_Versao0061_CodigoRepetidoOuInvalido_Recusa(string codigos, int indice)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        ConferirRecusa("0.0.61", codigos, $"'formularios[{indice}].codigo' fora do formato ou repetido.");
    }

    [Theory]
    [InlineData("0.0.59", "INSCRICAO,HABILITACAO")]
    [InlineData("0.0.60", "INSCRICAO,HABILITACAO")]
    [InlineData("0.0.59", "HABILITACAO,INSCRICAO,HABILITACAO")]
    [InlineData("0.0.60", "HABILITACAO,INSCRICAO,HABILITACAO")]
    public void LerFormularios_VersaoAnterior_ExigeOrdemOrdinal(string versao, string codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        int indice = codigos.Split(',').Length - 1;
        ConferirRecusa(versao, codigos, $"'formularios[{indice}].codigo' fora do formato, repetido ou fora da ordem ordinal.");
    }

    [Fact]
    public void SerializarLerSerializar_OrdemDeclarada_PreservaConteudo()
    {
        ProcessoSeletivo processo = Processo();
        JsonArray original = SerializacaoDosFormularios.SerializarFormularios(processo, Ordem());
        LeitorEnvelope leitor = new("0.0.61");
        (IReadOnlyList<FormularioProcesso> lidos, _) = LeituraDosFormularios.LerFormularios(
            leitor, new JsonObject { ["formularios"] = original.DeepClone() }, FormulariosDoDocumentoDeTeste.SemFases);
        leitor.Falhou.Should().BeFalse();
        JsonArray recodificado = SerializacaoDosFormularios.SerializarFormularios(processo, [.. lidos.Select(formulario => formulario.Codigo)]);
        JsonNode.DeepEquals(original, recodificado).Should().BeTrue();
    }

    [Fact]
    public void Exportar_OrdemDeclarada_PreservaSequencia()
    {
        JsonObject envelope = JsonNode.Parse(EnvelopesDeReferenciaDeTeste.Ler("envelope-rico.json"))!.AsObject();
        envelope["formularios"] = SerializacaoDosFormularios.SerializarFormularios(Processo(), Ordem());
        JsonObject exportado = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao()
            .Projetar(new VersaoPublicada(Guid.Empty, 1, DateTimeOffset.UnixEpoch, envelope.ToJsonString())).Value!;
        Codigos(exportado["formularios"]!.AsArray()).Should().Equal("INSCRICAO", "HABILITACAO");
    }

    private static void ConferirRecusa(string versao, string codigos, string mensagem)
    {
        LeitorEnvelope leitor = new(versao);
        JsonObject documento = Documento(codigos.Split(','));
        if (versao == "0.0.59")
            foreach (JsonObject formulario in documento["formularios"]!.AsArray().OfType<JsonObject>())
            {
                formulario.Remove(VinculosDaPreAnaliseNoEnvelope.DoFormulario("0.0.60")[0]);
                formulario.Remove(EnvioComCadastroEmAnaliseNoEnvelope.Chave);
            }
        LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Code.Should().Be("EnvelopeCodec.EnvelopeMalformado");
        leitor.Erro.Message.Should().Be(mensagem);
    }

    private static JsonObject Documento(params string[] codigos) =>
        FormularioComTermosNoEnvelope.Documento([.. codigos.Select(codigo => FormularioComTermosNoEnvelope.Formulario(codigo))]);

    private static string[] Codigos(JsonArray formularios) => [.. formularios.Select(formulario => formulario!["codigo"]!.GetValue<string>())];

    private static CodigoDoFormulario Codigo(string valor) => CodigoDoFormulario.Criar(valor).Value!;

    private static CodigoDoFormulario[] Ordem() => [Codigo("INSCRICAO"), Codigo("HABILITACAO")];

    private static ProcessoSeletivo Processo()
    {
        ProcessoSeletivo processo = ExemploDeConfiguracao.Entrada().Processo;
        foreach (CodigoDoFormulario codigo in Ordem())
            processo.DefinirFormulario(new FormularioDeclarado(codigo, null, true), null, FormulariosDoDocumentoDeTeste.Paginas(),
                itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio)
                .IsSuccess.Should().BeTrue();
        return processo;
    }
}
