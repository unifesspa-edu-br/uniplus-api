namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um cadastro aberto para análise: o que a lista mostra dele e o que a banca usa para decidir.</summary>
/// <param name="AvaliacaoId">O identificador do cadastro na banca.</param>
/// <param name="Modalidade">A modalidade em que a pessoa candidata foi convocada.</param>
/// <param name="Chamada">A chamada da convocação.</param>
/// <param name="Situacao">O código da situação do cadastro.</param>
/// <param name="AtribuidaAMim">Se o cadastro está com quem consulta.</param>
/// <param name="AtribuidaA">Com quem o cadastro está; só vai a quem conduz a banca, e só quando alguém está com ele.</param>
/// <param name="MotivosDeDecisao">Os motivos que o edital da chamada dá à banca, por tipo e código.</param>
/// <param name="ItensDeConferencia">Os itens a conferir neste cadastro, na ordem do edital da chamada.</param>
public sealed record CadastroAbertoDto(
    Guid AvaliacaoId,
    ModalidadeDoCadastroDto Modalidade,
    ChamadaDoCadastroDto Chamada,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string Situacao,
    bool AtribuidaAMim,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AvaliadorDoCadastroDto? AtribuidaA)
{
    public required IReadOnlyList<MotivoParaDecidirDto> MotivosDeDecisao { get; init; }

    public required IReadOnlyList<ItemAConferirDto> ItensDeConferencia { get; init; }
}

/// <param name="MotivoDeDecisaoId">O identificador que o parecer recebe para citar o motivo.</param>
/// <param name="Tipo">O tipo da decisão que o motivo fundamenta.</param>
/// <param name="Codigo">O código do motivo.</param>
/// <param name="Descricao">O texto do motivo no edital.</param>
/// <param name="Sentido">Se o motivo é favorável ou desfavorável à pessoa candidata.</param>
public sealed record MotivoParaDecidirDto(Guid MotivoDeDecisaoId, CodigoComRotulo<TipoMotivoDeDecisao> Tipo, string Codigo,
    string Descricao, CodigoComRotulo<SentidoDoMotivo> Sentido);

/// <param name="Chave">A chave do item na lista da banca.</param>
/// <param name="Texto">O que conferir.</param>
public sealed record ItemAConferirDto(string Chave, string Texto);
