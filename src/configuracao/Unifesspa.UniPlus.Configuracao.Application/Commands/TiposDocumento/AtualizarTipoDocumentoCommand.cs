namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Atualiza um tipo de documento existente. O <c>Codigo</c> é editável (diferente
/// da Modalidade), com nova checagem de unicidade entre vivos; os demais atributos
/// (nome, descrição, categoria, formatos, tamanho máximo, tipo equivalente e proteção do
/// documento) também podem ser editados. O <c>Id</c> é imutável. O ator (<c>updated_by</c>) é
/// carimbado server-side via <c>IUserContext</c>.
/// </summary>
/// <remarks>
/// <c>Codigo</c>, <c>Nome</c>, <c>Categoria</c> e os três campos da proteção são <c>string?</c>, não
/// <c>string</c> (ADR-0125) — ver justificativa equivalente em
/// <see cref="CriarTipoDocumentoCommand"/>.
/// </remarks>
public sealed record AtualizarTipoDocumentoCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Codigo,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Categoria,
    string? Descricao = null,
    [property: ObrigatorioNoContrato, AceitaCodigosDe<FormatoDoTipoDeDocumento>, Description("Códigos dos formatos aceitos: PDF, JPEG, PNG, DOCX, ODT, XLSX ou ODS.")]
    IReadOnlyList<string>? FormatosAceitos = null,
    [property: ObrigatorioNoContrato, Description("Tamanho máximo do arquivo em bytes, de 1 byte até 20 MB.")]
    long? TamanhoMaximoBytes = null,
    [property: AceitaCodigosDe<ClassificacaoDeProtecao>] string? ClassificacaoProtecao = null,
    string? FinalidadeTratamento = null,
    [property: AceitaCodigosDe<HipoteseLegalTratamento>] string? HipoteseLegal = null) : ICommand<Result>
{
    public DeclaracaoDoTipoDocumento Declaracao() =>
        new(
            Codigo, Nome, Descricao, Categoria, FormatosAceitos, TamanhoMaximoBytes,
            CodigoInformado<ClassificacaoDeProtecao>.Ler(ClassificacaoProtecao),
            FinalidadeTratamento,
            CodigoInformado<HipoteseLegalTratamento>.Ler(HipoteseLegal));
}
