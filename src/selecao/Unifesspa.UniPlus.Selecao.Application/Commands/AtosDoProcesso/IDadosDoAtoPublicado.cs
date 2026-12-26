namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

/// <summary>
/// O que todo comando que publica um ato do processo declara, qualquer que seja o tipo: o documento, quem
/// assina, a data e, quando o ato corrige outro, a indicação dele e o motivo.
/// </summary>
public interface IDadosDoAtoPublicado
{
    /// <summary>O processo que publica o ato.</summary>
    Guid ProcessoSeletivoId { get; }

    /// <summary>Número que o documento declara, quando o tipo o tem.</summary>
    string? Numero { get; }

    /// <summary>Data que o documento declara; não conta para prazo, vigência nem escolha do tipo de ato.</summary>
    DateOnly? DataDoAto { get; }

    /// <summary>Quem assina o ato; ausente, a forma do pedido o recusa quando o assinante vem do pedido.</summary>
    string? Assinante { get; }

    /// <summary>Falso quando os nomes de quem assina vêm de outro lugar, e o pedido não os traz.</summary>
    bool AssinanteVemDoPedido => true;

    /// <summary>O documento a publicar confirmado que é o principal, sempre PDF.</summary>
    Guid? DocumentoPrincipalId { get; }

    /// <summary>Os anexos, na ordem em que o ato os apresenta; nulo ou vazio quando não há.</summary>
    IReadOnlyList<AnexoSolicitadoDoAto>? Anexos { get; }

    /// <summary>O ato publicado que este corrige; nulo quando o ato não corrige nenhum.</summary>
    Guid? AtoCorrigidoId { get; }

    /// <summary>Motivo da correção; vem junto com <see cref="AtoCorrigidoId"/>.</summary>
    string? MotivoDaCorrecao { get; }
}
