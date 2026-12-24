namespace Unifesspa.UniPlus.Selecao.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// A permissão que libera cada classe de dado das pessoas do resultado preliminar. As análises são dado sensível: a banca e o motivo
/// podem revelar cor ou deficiência.
/// </summary>
public sealed class PortaDasPessoasDoResultadoPreliminar : IPortaDePermissaoPorPar
{
    public PermissionRequirement? Requisito(NaturezaDoItem natureza, ClassificacaoDeProtecao classificacao) =>
        (natureza, classificacao) switch
        {
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno) => PermissaoSelecao.DadosInternosConsultar.Requisito,
            (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel) => PermissaoSelecao.DadosSensiveisConsultar.Requisito,
            _ => null,
        };
}
