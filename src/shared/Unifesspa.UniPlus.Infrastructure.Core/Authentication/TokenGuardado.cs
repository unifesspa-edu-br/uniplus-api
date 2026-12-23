namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>
/// Token de serviço guardado para reaproveitar, com a validade dele no mesmo objeto imutável: quem lê sem trava nunca vê
/// um sem o outro. O texto do objeto não imprime o valor.
/// </summary>
internal sealed record TokenGuardado(string Valor, DateTimeOffset ExpiraEm)
{
    public override string ToString() => nameof(TokenGuardado);
}
