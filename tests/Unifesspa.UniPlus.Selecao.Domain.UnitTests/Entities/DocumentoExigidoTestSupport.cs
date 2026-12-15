namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class DocumentoExigidoTestSupport
{
    internal static Result<DocumentoExigido> Exigencia(
        Aplicabilidade? aplicabilidade = Aplicabilidade.Geral,
        bool obrigatorio = false,
        string? consequenciaDoDescumprimento = null,
        IReadOnlyList<CondicaoGatilho>? condicoes = null,
        IReadOnlyList<DocumentoExigidoBaseLegal>? basesLegais = null,
        int? tamanhoMaximoBytes = null) =>
        DocumentoExigido.Criar(ChaveLocal.Criar("exigencia_teste").Value, new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao),
            new AplicabilidadeDaExigencia(aplicabilidade, condicoes ?? []),
            new IndeferimentoDoDocumento(obrigatorio, consequenciaDoDescumprimento, basesLegais ?? []),
            new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, tamanhoMaximoBytes, null, null),
            null));

}
