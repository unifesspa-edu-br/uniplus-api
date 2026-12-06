namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cada campo, grupo e termo do documento congelado cita o código do formulário que o exige, e a leitura o liga de volta
/// ao formulário lido com esse código.
/// </summary>
public sealed class FormularioDosItensNoEnvelopeTests
{
    [Fact(DisplayName = "O campo serializado cita o código do formulário que o exige")]
    public void SerializarDadosColetados_Campo_CitaOCodigoDoFormulario()
    {
        FormulariosDoDocumento formularios = FormulariosDoDocumentoDeTeste.ComFormularios();
        DadoColetado campo = ItensDoFormularioDeTeste.Campo("DADO", 0, formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao)!);

        JsonArray serializado = SerializacaoDosDados.SerializarDadosColetados([campo], formularios.Formularios, null);

        serializado.Should().ContainSingle().Which!["formularioCodigo"]!.GetValue<string>().Should().Be("HABILITACAO");
    }

    [Fact(DisplayName = "Os campos saem pela ordem do código do formulário e, dentro dele, pela ordem do campo")]
    public void SerializarDadosColetados_CamposDeDoisFormularios_SaemPelaOrdemDoCodigo()
    {
        FormulariosDoDocumento formularios = FormulariosDoDocumentoDeTeste.ComFormularios();
        FormularioProcesso habilitacao = formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao)!;
        FormularioProcesso inscricao = formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaInscricao)!;
        DadoColetado[] campos =
        [
            ItensDoFormularioDeTeste.Campo("DADO_C", 1, inscricao),
            ItensDoFormularioDeTeste.Campo("DADO_B", 0, inscricao),
            ItensDoFormularioDeTeste.Campo("DADO_A", 0, habilitacao),
        ];

        JsonArray serializado = SerializacaoDosDados.SerializarDadosColetados(campos, formularios.Formularios, null);

        serializado.Select(static campo => campo!["codigoDoDado"]!.GetValue<string>()).Should().Equal("DADO_A", "DADO_B", "DADO_C");
    }

    [Fact(DisplayName = "O grupo serializado e os campos dele citam o código do formulário do grupo")]
    public void SerializarGruposColetados_Grupo_CitaOCodigoDoFormularioNoGrupoENosCampos()
    {
        FormulariosDoDocumento formularios = FormulariosDoDocumentoDeTeste.ComFormularios();
        GrupoColetado grupo = ItensDoFormularioDeTeste.Grupo("GRUPO", 0, formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaInscricao)!);

        JsonArray serializado = SerializacaoDosDados.SerializarGruposColetados([grupo], formularios.Formularios, null, []);

        JsonNode item = serializado.Should().ContainSingle().Subject!;
        item["formularioCodigo"]!.GetValue<string>().Should().Be("INSCRICAO");
        item["subitens"]!.AsArray().Should().ContainSingle().Which!["formularioCodigo"]!.GetValue<string>().Should().Be("INSCRICAO");
    }

    [Fact(DisplayName = "O campo que nenhum formulário do processo exige não é serializado")]
    public void SerializarDadosColetados_CampoSemFormulario_Falha()
    {
        DadoColetado semFormulario = DadoColetadoDeTeste.Coletando("DADO", 0).Construir();
        IReadOnlyList<FormularioProcesso> formularios = FormulariosDoDocumentoDeTeste.ComFormularios().Formularios;

        Action serializar = () => SerializacaoDosDados.SerializarDadosColetados([semFormulario], formularios, null);

        serializar.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "O campo lido fica ligado ao formulário lido com o código citado")]
    public void LerDadosColetados_CodigoDoFormulario_LigaOCampoAoFormulario()
    {
        FormulariosDoDocumento formularios = FormulariosDoDocumentoDeTeste.ComFormularios();
        FormularioProcesso habilitacao = formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao)!;
        JsonObject documento = Documento("dadosDosFormularios", SerializacaoDosDados.SerializarDadosColetados(
            [ItensDoFormularioDeTeste.Campo("DADO", 0, habilitacao)], formularios.Formularios, null));
        LeitorEnvelope leitor = new();

        (IReadOnlyList<DadoColetado> lidos, _) = LeituraDosDados.LerDadosColetados(leitor, documento, formularios);

        leitor.Falhou.Should().BeFalse();
        lidos.Should().ContainSingle().Which.FormularioId.Should().Be(habilitacao.Id);
    }

    [Fact(DisplayName = "O grupo lido, com os campos dele, fica ligado ao formulário lido com o código citado")]
    public void LerGruposColetados_CodigoDoFormulario_LigaOGrupoEOsCamposAoFormulario()
    {
        FormulariosDoDocumento formularios = FormulariosDoDocumentoDeTeste.ComFormularios();
        FormularioProcesso inscricao = formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaInscricao)!;
        JsonObject documento = Documento("gruposDosFormularios", SerializacaoDosDados.SerializarGruposColetados(
            [ItensDoFormularioDeTeste.Grupo("GRUPO", 0, inscricao)], formularios.Formularios, null, []));
        LeitorEnvelope leitor = new();

        IReadOnlyList<GrupoColetado> lidos = LeituraDosGrupos.LerGruposColetados(
            leitor, documento, new(StringComparer.Ordinal), [], formularios);

        leitor.Falhou.Should().BeFalse();
        GrupoColetado grupo = lidos.Should().ContainSingle().Subject;
        grupo.FormularioId.Should().Be(inscricao.Id);
        grupo.Subitens.Should().OnlyContain(campo => campo.FormularioId == inscricao.Id);
    }

    [Fact(DisplayName = "O grupo que cita formulário que o documento não traz é recusado")]
    public void LerGruposColetados_FormularioDesconhecido_Recusa()
    {
        FormulariosDoDocumento formularios = FormulariosDoDocumentoDeTeste.ComFormularios();
        JsonObject documento = Documento("gruposDosFormularios", SerializacaoDosDados.SerializarGruposColetados(
            [ItensDoFormularioDeTeste.Grupo("GRUPO", 0, formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaInscricao)!)], formularios.Formularios, null, []));
        documento["gruposDosFormularios"]![0]!["formularioCodigo"] = "OUTRO_FORMULARIO";
        LeitorEnvelope leitor = new();

        LeituraDosGrupos.LerGruposColetados(leitor, documento, new(StringComparer.Ordinal), [], formularios);

        leitor.Erro.Message.Should().Be("'gruposDosFormularios[0].formularioCodigo' não é o código de um formulário do documento.");
        leitor.Falha<object>().Errors.Should().ContainSingle().Which.Field.Should().Be("gruposDosFormularios[0].formularioCodigo");
    }

    [Fact(DisplayName = "O campo sem a chave do formulário é recusado")]
    public void LerDadosColetados_ChaveDoFormularioAusente_Recusa()
    {
        FormulariosDoDocumento formularios = FormulariosDoDocumentoDeTeste.ComFormularios();
        JsonObject documento = Documento("dadosDosFormularios", SerializacaoDosDados.SerializarDadosColetados(
            [ItensDoFormularioDeTeste.Campo("DADO", 0, formularios.De(FormulariosDoDocumentoDeTeste.CodigoDaInscricao)!)], formularios.Formularios, null));
        documento["dadosDosFormularios"]![0]!.AsObject().Remove("formularioCodigo");
        LeitorEnvelope leitor = new();

        LeituraDosDados.LerDadosColetados(leitor, documento, formularios);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("formularioCodigo");
    }

    [Fact(DisplayName = "Cada formulário serializado traz só os termos que ele exige")]
    public void SerializarFormularios_TermosDeDoisFormularios_CadaUmTrazOsSeus()
    {
        ProcessoSeletivo processo = ExemploDeConfiguracao.Entrada().Processo;
        DefinirFormularioComTermo(processo, "HABILITACAO", obrigatorio: true, "TERMO_DA_HABILITACAO");
        DefinirFormularioComTermo(processo, "ISENCAO_TAXA", obrigatorio: false, "TERMO_DA_ISENCAO");

        JsonArray serializado = SerializacaoDosFormularios.SerializarFormularios(processo);

        TermosPorFormulario(serializado, "HABILITACAO").Should().Equal("TERMO_DA_HABILITACAO");
        TermosPorFormulario(serializado, "ISENCAO_TAXA").Should().Equal("TERMO_DA_ISENCAO");
    }

    private static void DefinirFormularioComTermo(ProcessoSeletivo processo, string codigo, bool obrigatorio, string codigoDoTermo)
    {
        CodigoDoFormulario formulario = CodigoDoFormulario.Criar(codigo).Value!;
        processo.DefinirFormulario(new FormularioDeclarado(formulario, null, obrigatorio), null, FormulariosDoDocumentoDeTeste.Paginas(), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormulariosDoDocumentoDeTeste.Paginas()).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(formulario, [Termo(codigoDoTermo, 1)], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
    }

    private static string[] TermosPorFormulario(JsonArray formularios, string codigo) =>
        [.. formularios.Single(f => f!["codigo"]!.GetValue<string>() == codigo)!["termos"]!.AsArray()
            .Select(static t => t!["codigo"]!.GetValue<string>())];

    private static TermoExigidoFormulario Termo(string codigo, int ordem) =>
        TermoExigidoFormulario.Criar(
            codigo,
            ordem,
            new VersaoTermoEscolhida(Guid.NewGuid(), Guid.NewGuid(), "CATALOGO", 1, new ConteudoDaVersaoDoTermo("Termo fictício", "Texto fictício", "Base fictícia", "hash fictício")),
            null,
            Obrigatoriedade.Sempre).Value!;

    private static JsonObject Documento(string bloco, JsonArray itens) =>
        JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(new JsonObject { [bloco] = itens }))!.AsObject();
}
