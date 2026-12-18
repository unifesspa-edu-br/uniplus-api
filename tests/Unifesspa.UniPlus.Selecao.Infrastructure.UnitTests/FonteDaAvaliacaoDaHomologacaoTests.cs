namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class FonteDaAvaliacaoDaHomologacaoTests
{
    [Fact]
    public void PorFase_ItensDeFasesEEtapas_AgrupaMinimosEDescartaLugaresInvalidos()
    {
        Guid fase = Guid.NewGuid();
        Guid outraFase = Guid.NewGuid();
        DateTimeOffset instante = DateTimeOffset.UtcNow;
        IReadOnlyList<AvaliacaoIniciadaNoLugar> resultado = FonteDaAvaliacaoDaHomologacao.PorFase([
            (IdentidadeDoItemDoEdital.DaFase(fase, "A", null).Chave, instante.AddHours(2)),
            (IdentidadeDoItemDoEdital.DaFase(fase, "B", null).Chave, instante),
            (IdentidadeDoItemDoEdital.DaFase(outraFase, "A", null).Chave, instante.AddHours(1)),
            ($"etapa:{Guid.NewGuid():D}|A|-", instante),
            (IdentidadeDoItemDoEdital.DaFase(Guid.Empty, "A", null).Chave, instante),
            ("desconhecido", instante),
        ]);
        resultado.Should().HaveCount(2);
        resultado.Should().ContainSingle(a => a.Lugar.TipoFaseOrigemId == fase && a.Instante == instante);
        resultado.Should().ContainSingle(a => a.Lugar.TipoFaseOrigemId == outraFase && a.Instante == instante.AddHours(1));
    }
}
