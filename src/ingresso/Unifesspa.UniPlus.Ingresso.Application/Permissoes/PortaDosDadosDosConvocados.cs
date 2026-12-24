namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// A permissão que libera cada classe de dado de quem é convocado. Quem consulta os convocados alcança o dado interno,
/// que inclui a modalidade, e o pessoal; o nome e o CPF mascarado dependem de uma permissão, e o pedido do FADA, de outra.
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

    /// <summary>
    /// A permissão que o registro de acesso cita: a da classe mais alta que a linha mostra ou, sem nenhuma permitida, a de
    /// consultar os convocados.
    /// </summary>
    public static PermissionRequirement PermissaoExercida(DecisoesDaProjecao decisoes)
    {
        ArgumentNullException.ThrowIfNull(decisoes);

        return decisoes.Permitidas
            .Select(static permitida => permitida.Requisito)
            .MaxBy(static requisito => requisito.Sensibilidade) ?? PermissaoIngresso.ConvocacoesConsultar.Requisito;
    }
}
