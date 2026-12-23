namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// A permissão que libera cada classe de dado de quem é convocado. Quem consulta os convocados já alcança o dado interno e
/// o pessoal; o nome e o CPF mascarado, e as modalidades, dependem cada um da sua permissão.
/// </summary>
public sealed class PortaDosDadosDosConvocados : IPortaDePermissaoPorPar
{
    public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) =>
        (natureza, classificacao) switch
        {
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno or ClassificacaoDeProtecao.Pessoal) =>
                PermissaoIngresso.ConvocacoesConsultar.Requisito,
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Identificador) =>
                PermissaoIngresso.DadosIdentificadoresConsultar.Requisito,
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel) => PermissaoIngresso.DadosSensiveisConsultar.Requisito,
            _ => null,
        };
}
