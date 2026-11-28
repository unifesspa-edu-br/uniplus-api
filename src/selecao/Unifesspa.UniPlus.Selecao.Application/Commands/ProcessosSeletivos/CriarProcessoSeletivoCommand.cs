namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Domain.Enums;
using Domain.ValueObjects;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Cria a raiz do agregado <c>ProcessoSeletivo</c> em rascunho (CA-01).
/// Não tem validador automático: o handler decide a permissão na unidade do comando e só depois confere os dados.
/// </summary>
/// <param name="TipoProcessoOrigemId">Id de um tipo de processo ativo em Configuração, resolvido e congelado na criação.</param>
/// <param name="OrigemCandidatos">Código de <see cref="Domain.Enums.OrigemCandidatos"/>: de onde vêm os candidatos, exigido na criação.</param>
/// <param name="UnidadeAdministradoraOrigemId">Quem responde pelo certame (CA-04) — NOT NULL, exigido na criação, resolvido via <c>IUnidadeReader</c>.</param>
/// <param name="IdentificadorLegivel">Identificador legível do certame, em kebab-case — exigido na criação; de onde derivam o endereço público e a chave no acervo.</param>
/// <param name="LocalidadeCodigoIbge">Código IBGE do município cujo calendário rege a contagem dos prazos (UNI-REQ-0111) — exigido na criação, nunca deduzido da Unidade administradora.</param>
/// <param name="LocalidadeNome">Nome do município da localidade regente — cache de exibição.</param>
/// <param name="LocalidadeUf">UF da localidade regente — cache de exibição.</param>
[method: JsonConstructor]
public sealed record CriarProcessoSeletivoCommand(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Nome,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? TipoProcessoOrigemId,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    [property: AceitaCodigosDe<OrigemCandidatos>]
    string? OrigemCandidatos,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? UnidadeAdministradoraOrigemId,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? LocalidadeCodigoIbge,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? LocalidadeNome,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? LocalidadeUf,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? IdentificadorLegivel) : ICommand<Result<Guid>>
{
    /// <summary>Construtor de fixtures; o contrato HTTP canônico recebe somente o Id de origem.</summary>
    public CriarProcessoSeletivoCommand(
        string nome,
        TipoProcessoSnapshot? tipoProcesso,
        OrigemCandidatos origemCandidatos,
        Guid unidadeAdministradoraOrigemId,
        string? localidadeCodigoIbge,
        string? localidadeNome,
        string? localidadeUf,
        string? identificadorLegivel)
        : this(
            nome,
            tipoProcesso?.OrigemId ?? Guid.Empty,
            origemCandidatos.Codigo(),
            unidadeAdministradoraOrigemId,
            localidadeCodigoIbge,
            localidadeNome,
            localidadeUf,
            identificadorLegivel)
    {
    }

    /// <summary>
    /// A unidade administradora não veio, ou veio vazia: é recusada como campo obrigatório, sem ler nenhum cadastro.
    /// </summary>
    /// <remarks>
    /// <see cref="JsonIgnoreAttribute"/> porque este record é o corpo do POST: sem ele, o
    /// derivado entra no schema como propriedade gravável, e o cliente gerado exporia um
    /// campo de requisição que o servidor ignora.
    /// </remarks>
    [JsonIgnore]
    public bool UnidadeNaoInformada => UnidadeAdministradoraOrigemId.GetValueOrDefault() == Guid.Empty;

    /// <summary>
    /// Nenhum dos três campos da localidade foi informado — distinto de trio informado e
    /// incoerente, que o Kernel já nomeia por causa: uma esqueceu de declarar, a outra declarou errado.
    /// Fora do esquema, pelo mesmo motivo de <see cref="UnidadeNaoInformada"/>.
    /// </summary>
    [JsonIgnore]
    public bool LocalidadeNaoDeclarada =>
        string.IsNullOrWhiteSpace(LocalidadeCodigoIbge)
        && string.IsNullOrWhiteSpace(LocalidadeNome)
        && string.IsNullOrWhiteSpace(LocalidadeUf);
}
