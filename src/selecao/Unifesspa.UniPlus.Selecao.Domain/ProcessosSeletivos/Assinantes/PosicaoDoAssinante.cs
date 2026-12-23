namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Uma posição da lista de assinantes da fase, conferida no instante da emissão: a pessoa assina o documento
/// (<see cref="AssinanteApto"/>) ou fica de fora dele (<see cref="AssinantePulado"/>).
/// </summary>
/// <param name="Posicao">A posição na lista da fase, a partir de 1.</param>
public abstract record PosicaoDoAssinante(int Posicao);

/// <summary>Quem assina o documento, com o código da conta e o nome daquele momento.</summary>
public sealed record AssinanteApto(int Posicao, string Codigo, string Nome) : PosicaoDoAssinante(Posicao)
{
    // O código e o nome identificam a pessoa e não podem sair em registro nem em mensagem.
    public override string ToString() => nameof(AssinanteApto);
}

/// <summary>Quem não podia assinar na emissão. Guarda só a causa, sem dizer quem é.</summary>
public sealed record AssinantePulado(int Posicao, CausaDoAssinantePulado Causa) : PosicaoDoAssinante(Posicao);
