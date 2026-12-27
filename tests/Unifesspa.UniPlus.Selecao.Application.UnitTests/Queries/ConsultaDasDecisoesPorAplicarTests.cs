namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConsultaDasDecisoesPorAplicarTests
{
    private readonly CenarioDoDefinitivoDaClassificacao _cenario = new();
    private readonly ILeitorDasCorrecoesDoRecurso _correcoes = Substitute.For<ILeitorDasCorrecoesDoRecurso>();
    private readonly INotasDaDecisaoDeRecurso _notas = Substitute.For<INotasDaDecisaoDeRecurso>();

    [Theory]
    [InlineData(-1, "AGUARDA_APLICACAO_AUTOMATICA", null)]
    [InlineData(0, "PRECISA_DE_ACAO", "APLICACAO_NAO_CONFIRMADA")]
    public async Task ListarAsync_PrazoDaDecisao_IndicaSituacao(int diferencaEmTicks, string situacao, string? causa)
    {
        ArgumentNullException.ThrowIfNull(situacao);
        CenarioDaBancaQueJulga julgamento = new();
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(julgamento, SentidoDoMotivo.Desfavoravel);
        DateTimeOffset instante = CenarioDosProdutosPrevistos.Agora.AddMinutes(-5).AddTicks(-diferencaEmTicks);
        DecisaoPorAplicar decisao = new(julgamento.Julgamento.Decisao!.Id, julgamento.Julgamento.Id, instante);
        _notas.ObterJulgamentoAsync(_cenario.ProcessoId, decisao.JulgamentoId, default).Returns(julgamento.Julgamento);
        _correcoes.ListarPorAplicarAsync(_cenario.ProcessoId, Arg.Any<PedidoDaPaginaEmMemoria>(), default).Returns(new PaginaDasDecisoesPorAplicar([decisao], null, null));
        Result<PaginaDeDecisoesDeRecursoPorAplicar> resultado = await Consulta().ListarAsync(Pedido(), default);
        resultado.Value!.Itens.Single().Situacao.Codigo.Should().Be(situacao);
        (resultado.Value.Itens.Single().Causa?.Codigo).Should().Be(causa);
    }

    [Fact]
    public async Task ListarAsync_ImpedimentoDaNota_IndicaCausa()
    {
        CenarioDaBancaQueJulga julgamento = new();
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(julgamento, SentidoDoMotivo.Favoravel);
        DecisaoPorAplicar decisao = new(julgamento.Julgamento.Decisao!.Id, julgamento.Julgamento.Id, CenarioDosProdutosPrevistos.Agora);
        _notas.ObterJulgamentoAsync(_cenario.ProcessoId, decisao.JulgamentoId, default).Returns(julgamento.Julgamento);
        _correcoes.ListarPorAplicarAsync(_cenario.ProcessoId, Arg.Any<PedidoDaPaginaEmMemoria>(), default).Returns(new PaginaDasDecisoesPorAplicar([decisao], null, null));
        Result<PaginaDeDecisoesDeRecursoPorAplicar> resultado = await Consulta().ListarAsync(Pedido(), default);
        resultado.Value!.Itens.Single().Situacao.Codigo.Should().Be("PRECISA_DE_ACAO");
        resultado.Value.Itens.Single().Causa!.Codigo.Should().Be("CONFIGURACAO_INDISPONIVEL");
    }

    [Fact]
    public async Task ListarAsync_FalhaTecnicaEmUmaDecisao_MantemAOutra()
    {
        CenarioDaBancaQueJulga julgamento = new();
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(julgamento, SentidoDoMotivo.Desfavoravel);
        DecisaoPorAplicar falha = new(Guid.NewGuid(), Guid.NewGuid(), CenarioDosProdutosPrevistos.Agora);
        DecisaoPorAplicar normal = new(julgamento.Julgamento.Decisao!.Id, julgamento.Julgamento.Id, CenarioDosProdutosPrevistos.Agora);
        _notas.ObterJulgamentoAsync(_cenario.ProcessoId, falha.JulgamentoId, default).ThrowsAsync(new FalhaTecnicaNaAplicacaoDaNotaException(new InvalidOperationException()));
        _notas.ObterJulgamentoAsync(_cenario.ProcessoId, normal.JulgamentoId, default).Returns(julgamento.Julgamento);
        _correcoes.ListarPorAplicarAsync(_cenario.ProcessoId, Arg.Any<PedidoDaPaginaEmMemoria>(), default).Returns(new PaginaDasDecisoesPorAplicar([falha, normal], null, null));
        Result<PaginaDeDecisoesDeRecursoPorAplicar> resultado = await Consulta().ListarAsync(Pedido(), default);
        resultado.Value!.Itens[0].Causa!.Codigo.Should().Be("FALHA_TECNICA");
        resultado.Value.Itens[1].Situacao.Codigo.Should().Be("AGUARDA_APLICACAO_AUTOMATICA");
        resultado.Value.Itens[1].Causa.Should().BeNull();
    }

    [Fact]
    public async Task ListarAsync_ItemSemDecisao_RecusaSemListar()
    {
        ListarDecisoesDeRecursoPorAplicarQuery pedido = Pedido() with { Item = Pedido().Item with { ProdutoId = Guid.NewGuid() } };
        Result<PaginaDeDecisoesDeRecursoPorAplicar> resultado = await Consulta().ListarAsync(pedido, default);
        resultado.Error!.Code.Should().Be(CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao);
        await _correcoes.DidNotReceiveWithAnyArgs().ListarPorAplicarAsync(default, default!, default);
    }

    [Theory]
    [InlineData(PaginationDirection.Next)]
    [InlineData(PaginationDirection.Prev)]
    public async Task ListarAsync_ListaVazia_RepassaOsPontosDeContinuacao(PaginationDirection direcao)
    {
        (string SortKey, Guid Id) anterior = ("anterior", Guid.NewGuid());
        (string SortKey, Guid Id) proximo = ("proximo", Guid.NewGuid());
        ListarDecisoesDeRecursoPorAplicarQuery pedido = Pedido() with { Pagina = new(Guid.NewGuid(), "chave", 10, direcao) };
        _correcoes.ListarPorAplicarAsync(_cenario.ProcessoId, pedido.Pagina, default).Returns(new PaginaDasDecisoesPorAplicar([], anterior, proximo));
        Result<PaginaDeDecisoesDeRecursoPorAplicar> resultado = await Consulta().ListarAsync(pedido, default);
        resultado.Value!.Itens.Should().BeEmpty();
        resultado.Value.Anterior.Should().Be(anterior);
        resultado.Value.Proximo.Should().Be(proximo);
        await _correcoes.Received(1).ListarPorAplicarAsync(_cenario.ProcessoId, pedido.Pagina, default);
    }

    private ListarDecisoesDeRecursoPorAplicarQuery Pedido() => new(_cenario.ProcessoId,
        new(_cenario.Preliminar.Id, _cenario.Edital.VersaoPublicadaId, new UnidadeDaFase(Guid.NewGuid(), Guid.NewGuid())),
        new(null, null, 10, PaginationDirection.Next));

    private ConsultaDasDecisoesPorAplicar Consulta()
    {
        LeituraDoContextoDasNotas contexto = new(_cenario.Configuracoes, Substitute.For<IInscritosDaEdicaoDoEnem>(),
            Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>(), new(Substitute.For<IAvaliacoesDaEtapaReader>(), Substitute.For<ILeitorDosConflitosDoRetornoDoInep>()));
        return new(_cenario.Configuracoes, _correcoes, new(_cenario.Edital.Processos, _notas, contexto), new LeituraDireta(),
            new RelogioFixo(CenarioDosProdutosPrevistos.Agora));
    }

    private sealed class LeituraDireta : ILeituraNoMesmoInstante
    {
        public Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(leitura);
            return leitura(cancellationToken);
        }
    }
}
