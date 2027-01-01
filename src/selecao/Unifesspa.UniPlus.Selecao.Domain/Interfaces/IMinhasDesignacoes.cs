namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Dados de uma designação da conta e de sua situação no instante consultado.</summary>
public sealed record MinhaDesignacaoLida(
    Guid Id, Guid ProcessoId, Guid BancaId, string NumeroDaPortaria, DateOnly? DataDaPortaria,
    FuncaoNaBanca Funcao, TitularidadeNaBanca Titularidade, DateTimeOffset VigenteDe,
    DateTimeOffset? VigenteAte, bool Revogada, bool Vigente, bool Substituida, bool EstaSubstituindo);

/// <summary>Consulta as designações efetivadas de uma pessoa.</summary>
public interface IMinhasDesignacoes
{
    /// <summary>Lista as designações da pessoa, com os indicadores apurados no instante informado.</summary>
    Task<IReadOnlyList<MinhaDesignacaoLida>> ListarAsync(PessoaDaBanca pessoa, DateTimeOffset instante, CancellationToken cancellationToken);
}
