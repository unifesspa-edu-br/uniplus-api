namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// A permissão da Seleção de publicar os documentos de uma fase, para o módulo que publica um deles junto com o que grava.
/// O catálogo de permissões da Seleção usa o mesmo código e o mesmo nome.
/// </summary>
public static class PermissaoDePublicarDocumentosDaFase
{
    public const string Codigo = "selecao:documentos-da-fase:publicar";

    public const string Nome = "Publicar documentos da fase";

    // Os documentos da fase trazem o nome de quem assina, que é dado pessoal.
    public const string BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III";

    public static PermissionRequirement Requisito { get; } = PermissionRequirement
        .From(Codigo, ClassificacaoDeProtecao.Interno, BaseLegal, escopoContextoObrigatorio: [CamposDeContexto.UnidadeProprietariaId])
        .Value!;
}
