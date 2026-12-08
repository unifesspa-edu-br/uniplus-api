namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Cria um tipo de documento classificatório: código (chave natural), nome,
/// descrição opcional, categoria (token canônico UPPER_SNAKE), formatos aceitos e
/// tamanho máximo obrigatórios.
/// O ator de auditoria (<c>created_by</c>) é carimbado server-side via
/// <c>IUserContext</c>, não no payload.
/// </summary>
/// <remarks>
/// <c>Codigo</c>, <c>Nome</c>, <c>Categoria</c> e os três campos da proteção são <c>string?</c>, não
/// <c>string</c> (ADR-0125): sem validator FluentValidation garantindo não-nulo a
/// montante, o model binding automático do <c>[ApiController]</c> interceptaria um
/// campo ausente/nulo com um 400 genérico do ASP.NET, antes de o domínio rodar.
/// </remarks>
public sealed record CriarTipoDocumentoCommand(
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
    [property: AceitaCodigosDe<HipoteseLegalTratamento>] string? HipoteseLegal = null) : ICommand<Result<Guid>>
{
    public DeclaracaoDoTipoDocumento Declaracao() =>
        new(
            Codigo, Nome, Descricao, Categoria, FormatosAceitos, TamanhoMaximoBytes,
            CodigoInformado<ClassificacaoDeProtecao>.Ler(ClassificacaoProtecao),
            FinalidadeTratamento,
            CodigoInformado<HipoteseLegalTratamento>.Ler(HipoteseLegal));
}
