namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListarInscricoesAindaSemLinhaQueryHandlerTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IInscricoesAindaSemLinhaDoEnemReader _leitor = Substitute.For<IInscricoesAindaSemLinhaDoEnemReader>();
    private readonly ILoteDeNotasDoEnemRepository _lotes = Substitute.For<ILoteDeNotasDoEnemRepository>();

    [Fact]
    public async Task Listar_EdicaoSemImportacao_RepassaTodasAsInscricoesEnviadas()
    {
        Guid[] inscricoes = [Guid.NewGuid(), Guid.NewGuid()];
        PrepararPagina(inscricoes, null);

        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync();

        resultado.Value!.Items.Select(i => i.InscricaoId).Should().Equal(inscricoes);
        await _leitor.Received(1).ListarAsync(Arg.Is<PedidoDeInscricoesAindaSemLinha>(p =>
            p.ProcessoSeletivoId == _cenario.ProcessoId && p.EtapaProcessoId == _cenario.EtapaDoEnem.Id
            && p.EdicaoCodigo == "2025" && !p.IncluirTotal), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, null)]
    public async Task Listar_TotalSomenteQuandoPedido_RepassaTotal(bool incluirTotal, int? total)
    {
        PrepararPagina([], total);

        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(incluirTotal);

        resultado.Value!.Total.Should().Be(total);
        await _leitor.Received(1).ListarAsync(Arg.Is<PedidoDeInscricoesAindaSemLinha>(p => p.IncluirTotal == incluirTotal), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_EscopoInvalido_RepassaMesmaRecusaSemConsultarInscricoes()
    {
        Guid etapa = Guid.NewGuid();
        Result<EscopoDeNotasDoEnem> esperado = await Escopos().ResolverAsync(_cenario.ProcessoId, etapa, "2025", false, CancellationToken.None);

        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(etapa: etapa);

        resultado.Error.Should().Be(esperado.Error);
        resultado.IsFailure.Should().BeTrue();
        await _leitor.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact]
    public async Task Listar_InscritoIdentificado_TrazCpfMascaradoSemCpfCompleto()
    {
        Guid inscricao = Guid.NewGuid();
        PrepararPagina([inscricao], null);
        _lotes.ObterInscritosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, InscritoDoLote> { [inscricao] = new("1", PersonasDeTeste.NomeFernandaDrumond,
                PersonasDeTeste.FernandaDrumond.Mascarado, Guid.NewGuid(), null, null) });

        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync();

        resultado.Value!.Items.Single().CpfMascarado.Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
        JsonSerializer.Serialize(resultado.Value).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
    }

    private void PrepararPagina(Guid[] inscricoes, int? total)
    {
        _leitor.ListarAsync(Arg.Any<PedidoDeInscricoesAindaSemLinha>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaDeInscricoesAindaSemLinha(inscricoes, false, false, total));
        _lotes.ObterInscritosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, InscritoDoLote>());
    }

    private ResolvedorDoEscopoDeNotasDoEnem Escopos() => new(_cenario.Processos, _cenario.Codecs);

    private Task<Result<ListarInscricoesAindaSemLinhaResult>> ListarAsync(bool incluirTotal = false, Guid? etapa = null) =>
        ListarInscricoesAindaSemLinhaQueryHandler.Handle(
            new(_cenario.ProcessoId, etapa ?? _cenario.EtapaDoEnem.Id, "2025", null, 100, PaginationDirection.Next, incluirTotal),
            Escopos(), _leitor, _lotes, new ContextoDaVersaoFixadaResolver(_cenario.Processos, _cenario.Codecs),
            NullLogger<ListarInscricoesAindaSemLinhaQuery>.Instance, CancellationToken.None);
}
