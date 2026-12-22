namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record CopiaDoTipoDeDocumento(Guid Id, string Codigo, string Nome, string Categoria, ProtecaoDoDocumento Protecao)
{
    public PadraoDeArquivoDoTipo? PadraoDeArquivo { get; init; }
}

public sealed record PadraoDeArquivoDoTipo(IReadOnlyList<string> Formatos, IReadOnlyList<string> FormatosForaDaSelecao, long TamanhoMaximoBytes)
{
    public PadraoDeArquivoDoTipo(IReadOnlyList<string> formatos, long tamanhoMaximoBytes) : this(formatos, [], tamanhoMaximoBytes) { }

    internal int? TamanhoMaximoParaExigencia => TamanhoMaximoBytes is >= int.MinValue and <= int.MaxValue
        ? (int)TamanhoMaximoBytes : null;
}

/// <summary>A fase, a etapa e o formulário em que o documento é coletado: toda exigência pertence a um formulário.</summary>
public sealed record MomentoDaExigencia(Guid FaseId, Guid? EtapaId, CodigoDoFormulario Formulario);

public sealed record AplicabilidadeDaExigencia(Aplicabilidade? Tipo, IReadOnlyList<CondicaoGatilho> Condicoes);

public sealed record IndeferimentoDoDocumento(bool? Obrigatorio, string? ConsequenciaDoDescumprimento, IReadOnlyList<DocumentoExigidoBaseLegal> BasesLegais);

public sealed record DocumentoExigidoDeclarado(
    CopiaDoTipoDeDocumento Tipo, MomentoDaExigencia Momento, AplicabilidadeDaExigencia Aplicabilidade,
    IndeferimentoDoDocumento Indeferimento, RequisitosDoDocumento Requisitos, IReadOnlyList<string>? DadosComprovados,
    ChaveLocal? ExigenciaDeEnvioChave = null);
