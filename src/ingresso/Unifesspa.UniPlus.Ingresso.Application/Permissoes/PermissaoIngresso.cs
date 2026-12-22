namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>Permissões do módulo Ingresso (ADR-0078, ADR-0151).</summary>
[ModuloDePermissoes("ingresso")]
public enum PermissaoIngresso
{
    /// <summary>Publicar chamadas, na unidade que conduz a fase.</summary>
    [Permissao(
        "ingresso:chamadas:publicar",
        "Publicar chamadas",
        "Publicar chamadas e adiar o fim do envio",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ChamadasPublicar = 1,
}
