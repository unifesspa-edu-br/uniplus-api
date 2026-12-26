namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As exigências que os testes acrescentam ao edital do PSR: um documento obrigatório e um facultativo no formulário do recurso, um que
/// se repete por pessoa da família e um do formulário de inscrição. Os identificadores são fixos porque o edital é lido a cada pedido.
/// </summary>
internal static class DocumentosNoRecursoDoPsr
{
    internal static readonly Guid Laudo = Guid.Parse("01a30000-0000-7000-8000-000000000001");
    internal static readonly Guid Complementar = Guid.Parse("01a30000-0000-7000-8000-000000000002");
    internal static readonly Guid PorPessoaDaFamilia = Guid.Parse("01a30000-0000-7000-8000-000000000003");
    internal static readonly Guid DaInscricao = Guid.Parse("01a30000-0000-7000-8000-000000000004");
    internal const int TamanhoMaximo = 2048;

    // Cada documento é exigido na fase do formulário que o entrega: o do recurso é da fase do resultado final.
    private static readonly Guid FaseDaInscricao = Guid.Parse("01a26286-9fcc-7b15-9016-fc2cc9e9a21a");
    private static readonly Guid FaseDoFormularioDoRecurso = Guid.Parse("01a26286-9fce-74af-8c37-3b4aa8e4df32");
    private static readonly CodigoDoFormulario DoRecurso = CodigoDoFormulario.Criar(RecursoContraAClassificacaoDoPsr.Formulario).Value!;

    internal static ExigenciasDeclaradas Acrescentar(ExigenciasDeclaradas doEdital)
    {
        DocumentoExigidoDeTeste noRecurso = DocumentoExigidoDeTeste.Novo().NaFase(FaseDoFormularioDoRecurso).NoFormulario(DoRecurso).ComTamanhoMaximo(TamanhoMaximo);
        DocumentoExigido[] documentos =
        [
            noRecurso.ComTipo("LAUDO", "Laudo", "SAUDE").Reidratar(Laudo),
            noRecurso.ComTipo("COMPLEMENTAR", "Documento complementar", "OUTROS").Facultativa().Reidratar(Complementar),
            noRecurso.ComTipo("RENDA", "Comprovante de renda", "RENDA").Reidratar(PorPessoaDaFamilia),
            DocumentoExigidoDeTeste.Novo().NaFase(FaseDaInscricao).ComTipo("HISTORICO", "Histórico escolar", "ESCOLAR").Reidratar(DaInscricao),
        ];

        return new(
            [.. doEdital.DocumentosExigidos, .. documentos],
            [.. doEdital.RegrasDeComprovacao, .. documentos.Select(static (documento, indice) => Regra(documento, indice))]);
    }

    private static RegraDeComprovacao Regra(DocumentoExigido documento, int indice) => RegraDeComprovacao.ReidratarRegraDeDocumento(
        documento.Id, 100 + indice, documento, quantidadeMinima: 1, distincao: null,
        documento.Id == PorPessoaDaFamilia ? "COMPOSICAO_FAMILIAR" : null);
}
