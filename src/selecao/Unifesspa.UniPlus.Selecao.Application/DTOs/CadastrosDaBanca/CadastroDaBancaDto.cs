namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um cadastro que a banca recebeu para avaliar.</summary>
/// <param name="AvaliacaoId">O identificador do cadastro na banca.</param>
/// <param name="NumeroInscricao">O número da inscrição.</param>
/// <param name="Nome">O nome de exibição da pessoa candidata, o social quando ela o prefere; ausente quando a inscrição não tem nome.</param>
/// <param name="Modalidade">A modalidade em que a pessoa candidata foi convocada.</param>
/// <param name="Chamada">A chamada da convocação.</param>
/// <param name="Situacao">O código da situação do cadastro.</param>
/// <param name="AtribuidaAMim">Se o cadastro está com quem consulta.</param>
/// <param name="AtribuidaA">Com quem o cadastro está; ausente quando ninguém está com ele.</param>
public sealed record CadastroDaBancaDto(
    Guid AvaliacaoId,
    string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome,
    ModalidadeDoCadastroDto Modalidade,
    ChamadaDoCadastroDto Chamada,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string Situacao,
    bool AtribuidaAMim,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AvaliadorDoCadastroDto? AtribuidaA)
{
    /// <summary>O resumo da votação; vem na lista e na busca, só no cadastro que a banca decide por votação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VotacaoNaListaDto? Votacao { get; init; }

    /// <summary>Se o cadastro está reservado a quem concluiu a pré-análise; ausente quando a banca decide por votação, em que ninguém assume o cadastro.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Reservado { get; init; } = false;

    /// <summary>Se a reserva é de quem consulta; ausente quando a banca decide por votação, em que ninguém assume o cadastro.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ReservadoAMim { get; init; } = false;

    /// <summary>A quem o cadastro está reservado; ausente quando ele não está reservado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AvaliadorDoCadastroDto>? ReservadoA { get; init; }

    // A impressão padrão do registro levaria o nome aos logs.
    public override string ToString() => nameof(CadastroDaBancaDto);
}

/// <param name="Codigo">O código da modalidade.</param>
/// <param name="Nome">O nome dela no edital que a chamada segue.</param>
public sealed record ModalidadeDoCadastroDto(string Codigo, string Nome);

/// <param name="Id">O identificador da chamada.</param>
/// <param name="Numero">O número da chamada no processo, a partir de 1.</param>
public sealed record ChamadaDoCadastroDto(Guid Id, int Numero);

/// <param name="DesignacaoId">A designação da pessoa na banca.</param>
/// <param name="Nome">O nome informado pela unidade; nulo quando ela não o informou.</param>
public sealed record AvaliadorDoCadastroDto(Guid DesignacaoId, string? Nome);
