namespace Unifesspa.UniPlus.Authorization.Catalogo;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Qualifica um membro de enum de permissões: o código que é o contrato, o texto
/// legível e os metadados que condicionam a decisão de acesso (ADR-0078, ADR-0151).
/// </summary>
/// <remarks>
/// O código é declarado à mão e nunca derivado do nome do membro: ele é o nome do
/// papel no provedor de identidade, e renomear o membro não pode mudá-lo.
/// </remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class PermissaoAttribute : Attribute
{
    private static readonly string[] CamposDaFase =
    [
        CamposDeContexto.UnidadeProprietariaId,
        CamposDeContexto.ProcessoId,
        CamposDeContexto.FaseId,
        CamposDeContexto.BancaId,
    ];

    private static readonly string[] CamposDaEtapa =
    [
        CamposDeContexto.UnidadeProprietariaId,
        CamposDeContexto.ProcessoId,
        CamposDeContexto.FaseId,
        CamposDeContexto.EtapaId,
        CamposDeContexto.BancaId,
    ];

    private static readonly string[] CamposDaInscricaoNaEtapa = [.. CamposDaEtapa, CamposDeContexto.InscricaoId];

    /// <summary>Cria a qualificação de uma permissão.</summary>
    /// <param name="codigo">Código <c>{módulo}:{resource}:{ação}</c>.</param>
    /// <param name="nome">Nome legível, em pt-BR.</param>
    /// <param name="descricao">Descrição do que a permissão autoriza, em pt-BR.</param>
    /// <param name="sensibilidade">Sensibilidade do dado que a operação retorna.</param>
    public PermissaoAttribute(string codigo, string nome, string descricao, ClassificacaoDeProtecao sensibilidade)
    {
        Codigo = codigo;
        Nome = nome;
        Descricao = descricao;
        Sensibilidade = sensibilidade;
    }

    /// <summary>Código da permissão.</summary>
    public string Codigo { get; }

    /// <summary>Nome legível.</summary>
    public string Nome { get; }

    /// <summary>Descrição do que a permissão autoriza.</summary>
    public string Descricao { get; }

    /// <summary>Sensibilidade do dado que a operação retorna.</summary>
    public ClassificacaoDeProtecao Sensibilidade { get; }

    /// <summary>
    /// De que natureza é o item que a permissão libera na projeção da resposta, a classificação sendo a sensibilidade
    /// dela. Só a permissão de consulta que declara natureza participa da projeção; as ações continuam decididas no
    /// endpoint.
    /// </summary>
    public NaturezaDoItem Natureza { get; init; }

    /// <summary>Base legal padrão. Vazia quando o dado é público.</summary>
    public string? BaseLegal { get; init; }

    /// <summary>A permissão exige multifator satisfeito.</summary>
    public bool RequerMfa { get; init; }

    /// <summary>A permissão exige dupla aprovação válida.</summary>
    public bool RequerDuplaAprovacao { get; init; }

    /// <summary>
    /// Campos do contexto do resource que a permissão exige presentes, listados um a um. Não se declara junto com
    /// <see cref="EscopoNaBanca"/>.
    /// </summary>
    public string[]? EscopoContextoObrigatorio { get; init; }

    /// <summary>O conjunto de campos que um ato de banca exige presentes, no lugar da lista escrita um a um.</summary>
    public EscopoNaBanca EscopoNaBanca { get; init; }

    /// <summary>Verificações contextuais adicionais que a decisão orquestra.</summary>
    public string[]? VerificacoesDeContexto { get; init; }

    /// <summary>
    /// A permissão só pode ser reunida por perfis de governança. Um perfil comum que a
    /// reunisse criaria, na prática, um gestor de acessos sem o ato de designação e fora
    /// da conta do mínimo de gestores.
    /// </summary>
    public bool ReservadaAGovernanca { get; init; }

    /// <summary>O requisito que o ponto de decisão avalia, montado dos metadados declarados, ou a recusa deles.</summary>
    internal Result<PermissionRequirement> Requisito() =>
        PermissionRequirement.From(
            Codigo,
            Sensibilidade,
            BaseLegal,
            RequerMfa,
            RequerDuplaAprovacao,
            CamposExigidos(),
            VerificacoesDeContexto);

    private string[]? CamposExigidos() => EscopoNaBanca switch
    {
        EscopoNaBanca.Fase => CamposDaFase,
        EscopoNaBanca.Etapa => CamposDaEtapa,
        EscopoNaBanca.InscricaoNaEtapa => CamposDaInscricaoNaEtapa,
        _ => EscopoContextoObrigatorio,
    };
}
