namespace Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>Chamada válida para teste; cada propriedade muda só o que o teste quer provar.</summary>
public sealed class ChamadaDeTeste
{
    public static readonly DateTimeOffset Publicacao = new(2026, 1, 15, 9, 30, 0, TimeSpan.Zero);

    public Guid ProcessoSeletivoId { get; init; } = Guid.NewGuid();

    public string FaseChave { get; init; } = "habilitacao";

    public int Numero { get; init; } = 1;

    public DateTimeOffset DataPublicacao { get; init; } = Publicacao;

    public Chamada Construir() => Chamada.Criar(
        ProcessoSeletivoId,
        ChaveLocal.Criar(FaseChave).Value,
        Guid.NewGuid(),
        Numero,
        PeriodoDeEnvio.Criar(Publicacao.AddDays(1), Publicacao.AddDays(5)).Value!,
        DataPublicacao).Value!;
}
