namespace Unifesspa.UniPlus.Ingresso.Contracts;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>A permissão de consultar os convocados na unidade responsável pela fase.</summary>
public static class PermissaoDeConsultarConvocados
{
    public const string Codigo = "ingresso:convocacoes:consultar";

    public const string Nome = "Consultar convocados";

    public static PermissionRequirement Requisito { get; } = PermissionRequirement
        .From(Codigo, ClassificacaoDeProtecao.Pessoal, "Lei nº 13.709/2018 (LGPD), art. 7º, III",
            escopoContextoObrigatorio: [CamposDeContexto.UnidadeProprietariaId])
        .Value!;
}
