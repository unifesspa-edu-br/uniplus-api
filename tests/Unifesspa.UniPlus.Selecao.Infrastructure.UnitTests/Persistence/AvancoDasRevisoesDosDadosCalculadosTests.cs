namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// Depois de salvos os dados calculados, as revisões avançam em bloco: um comando por revisão lida, em partes de tamanho limitado, e a
/// primeira parte que não bate encerra o avanço.
/// </summary>
public sealed class AvancoDasRevisoesDosDadosCalculadosTests
{
    private const int LimitePorComando = 1000;
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();

    [Fact(DisplayName = "As inscrições lidas na mesma revisão avançam juntas, e cada revisão lida tem o próprio comando")]
    public async Task Avancar_AgrupaPelaRevisaoLida()
    {
        (Guid primeira, Guid segunda, Guid outra) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        AsRevisoesAvancam(true);

        (await AvancarAsync(new() { [primeira] = 3, [outra] = 5, [segunda] = 3 })).Should().BeTrue();

        await _inscricoes.Received(1).TentarAvancarRevisoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { primeira, segunda })), 3, Arg.Any<CancellationToken>());
        await _inscricoes.Received(1).TentarAvancarRevisoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == outra), 5, Arg.Any<CancellationToken>());
        _inscricoes.ReceivedCalls().Should().HaveCount(2);
    }

    [Fact(DisplayName = "Mais inscrições que o limite do comando avançam em partes, sem deixar nenhuma de fora")]
    public async Task Avancar_AcimaDoLimite_DivideEmPartes()
    {
        List<Guid> avancadas = [];
        List<int> tamanhos = [];
        _inscricoes.TentarAvancarRevisoesAsync(Arg.Do<IReadOnlyCollection<Guid>>(ids => { avancadas.AddRange(ids); tamanhos.Add(ids.Count); }), 1, Arg.Any<CancellationToken>()).Returns(true);
        Dictionary<Guid, int> lidas = Enumerable.Range(0, LimitePorComando + 1).ToDictionary(static _ => Guid.CreateVersion7(), static _ => 1);

        (await AvancarAsync(lidas)).Should().BeTrue();

        tamanhos.Should().Equal(LimitePorComando, 1);
        avancadas.Should().BeEquivalentTo(lidas.Keys);
    }

    [Fact(DisplayName = "Se uma parte não avança por inteiro, o resultado é falso e as seguintes nem são tentadas")]
    public async Task Avancar_ParteNaoBate_DevolveFalso()
    {
        AsRevisoesAvancam(false);

        (await AvancarAsync(new() { [Guid.CreateVersion7()] = 1, [Guid.CreateVersion7()] = 2 })).Should().BeFalse();

        _inscricoes.ReceivedCalls().Should().ContainSingle();
    }

    [Fact(DisplayName = "Sem inscrição que tenha recebido resposta, não há revisão a avançar")]
    public async Task Avancar_SemInscricoes_NadaFaz()
    {
        (await AvancarAsync([])).Should().BeTrue();

        _inscricoes.ReceivedCalls().Should().BeEmpty();
    }

    private void AsRevisoesAvancam(bool avancam) => _inscricoes.TentarAvancarRevisoesAsync(default!, default, default).ReturnsForAnyArgs(avancam);

    private Task<bool> AvancarAsync(Dictionary<Guid, int> lidas) =>
        new GravacaoDosDadosCalculados(dbContext: null!, _inscricoes, historicos: null!, encryption: null!, cifrasLidas: null!).TentarAvancarRevisoesAsync(lidas);
}
