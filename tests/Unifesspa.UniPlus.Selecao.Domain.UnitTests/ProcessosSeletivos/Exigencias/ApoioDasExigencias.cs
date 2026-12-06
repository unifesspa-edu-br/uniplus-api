namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDasExigencias
{
    internal static readonly string CodigoDoTipoDeDocumentoLongo = new('A', 55);
    internal static readonly string NomeDoTipoDeDocumentoLongo = new('B', 90);

    internal static DocumentoExigidoBuilder DocumentoComTipoLongo() => new DocumentoExigidoBuilder()
        .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), CodigoDoTipoDeDocumentoLongo,
            NomeDoTipoDeDocumentoLongo, "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal));

    internal static ConfiguracaoDeclarada Configuracao(DocumentoExigido[] documentos, params RegraDeComprovacao[] regras) =>
        ProcessoConformeFactory.Criar().Declaracao().ComExigencias(new ExigenciasDeclaradas(documentos, regras));
}
