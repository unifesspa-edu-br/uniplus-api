namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class DocumentosSemRegraDeDocumentoTests
{
    private static DocumentoExigido Novo() => Exigencia(Guid.CreateVersion7());
    private static RegraDeComprovacao Regra(DocumentoExigido documento) => RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!;
    private static RegraDeComprovacao Grupo(RegraDeComprovacao item) => RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 0, [], [item]).Value!;

    [Fact]
    public void DocumentosSemRegraDeDocumento_TodosCitados_NenhumPendente()
    {
        DocumentoExigido documento = Novo();
        new ExigenciasDeclaradas([documento], [Regra(documento)]).DocumentosSemRegraDeDocumento().Should().BeEmpty();
    }

    [Fact]
    public void DocumentosSemRegraDeDocumento_SemRegraNoTopo_ApontaDocumento()
    {
        DocumentoExigido documento = Novo();
        new ExigenciasDeclaradas([documento], []).DocumentosSemRegraDeDocumento().Should().Equal(documento);
    }

    [Fact]
    public void DocumentosSemRegraDeDocumento_CitadoEmGrupoAninhado_NaoAponta()
    {
        DocumentoExigido documento = Novo();
        new ExigenciasDeclaradas([documento], [Grupo(Grupo(Regra(documento)))]).DocumentosSemRegraDeDocumento().Should().BeEmpty();
    }

    [Fact]
    public void DocumentosSemRegraDeDocumento_GrupoCitaOutroDocumento_ApontaPendente()
    {
        DocumentoExigido documento = Novo();
        new ExigenciasDeclaradas([documento], [Grupo(Regra(Novo()))]).DocumentosSemRegraDeDocumento().Should().Equal(documento);
    }

    [Fact]
    public void DocumentosSemRegraDeDocumento_DoisPendentes_PreservaOrdem()
    {
        DocumentoExigido primeiro = Novo();
        DocumentoExigido segundo = Novo();
        new ExigenciasDeclaradas([primeiro, segundo], []).DocumentosSemRegraDeDocumento().Should().Equal(primeiro, segundo);
    }

    [Fact]
    public void DocumentosSemRegraDeDocumento_OpcionalSemEfeito_ApontaPendente()
    {
        DocumentoExigido documento = DocumentoGeral(Guid.CreateVersion7(), false, "SEM_EFEITO_NO_RESULTADO");
        new ExigenciasDeclaradas([documento], []).DocumentosSemRegraDeDocumento().Should().Equal(documento);
    }
}
