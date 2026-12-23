namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// A permissão que libera cada classe de dado de quem é convocado. Quem consulta os convocados alcança o dado interno,
/// que inclui a modalidade, e o pessoal.
/// </summary>
public sealed class PortaDosDadosDosConvocados : IPortaDePermissaoPorPar
{
    public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) =>
        (natureza, classificacao) switch
        {
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno or ClassificacaoDeProtecao.Pessoal) =>
                PermissaoIngresso.ConvocacoesConsultar.Requisito,
            _ => null,
        };
}
