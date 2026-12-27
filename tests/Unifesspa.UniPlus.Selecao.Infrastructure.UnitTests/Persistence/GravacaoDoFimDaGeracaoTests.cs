namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As tentativas de gravar o fim da geração quando a trava está ocupada, sem banco e sem esperar.</summary>
public sealed class GravacaoDoFimDaGeracaoTests : IDisposable
{
    private readonly ContextoSemBanco _contexto = ContextoSemBanco.Criar();
    private readonly FakeTimeProvider _relogio = new();
    private readonly RelogioQueAvancaNasEsperas _esperas;
    private readonly GravacaoDoFimDaGeracao _gravacao;
    private readonly List<int> _rastreadasNoInicio = [];

    public GravacaoDoFimDaGeracaoTests()
    {
        _esperas = new(_relogio);
        _gravacao = new(_contexto, _esperas, NullLogger<GravacaoDoFimDaGeracao>.Instance);
    }

    public void Dispose() => _contexto.Dispose();

    [Fact(DisplayName = "Com a trava livre, grava na primeira tentativa, sem esperar")]
    public async Task Executar_TravaLivre_GravaUmaVez()
    {
        await _gravacao.ExecutarAsync(OcupadaPor(0), CancellationToken.None);

        _contexto.Transacoes.Should().ContainSingle().Which.Confirmada.Should().BeTrue();
        _esperas.Esperas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com a trava ocupada, espera 1, 2, 5 e 10 segundos e depois tenta a cada 10, cada vez em outra transação")]
    public async Task Executar_TravaOcupada_EsperaETentaDeNovo()
    {
        await _gravacao.ExecutarAsync(OcupadaPor(6), CancellationToken.None);

        _esperas.Esperas.Select(static espera => espera.TotalSeconds).Should().Equal(1, 2, 5, 10, 10, 10);
        _contexto.Transacoes.Select(static transacao => transacao.Confirmada).Should().Equal(false, false, false, false, false, false, true);
    }

    [Fact(DisplayName = "Nenhuma tentativa encontra o que a anterior deixou no contexto")]
    public async Task Executar_TravaOcupada_ComecaComOContextoLimpo()
    {
        await _gravacao.ExecutarAsync(OcupadaPor(2), CancellationToken.None);

        _rastreadasNoInicio.Should().Equal(0, 0, 0);
        _contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact(DisplayName = "O cancelamento encerra as tentativas sem gravar nada")]
    public async Task Executar_CanceladaDuranteAEspera_Encerra()
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30), _relogio);

        await FluentActions.Awaiting(() => _gravacao.ExecutarAsync(OcupadaPor(int.MaxValue), prazo.Token)).Should().ThrowAsync<OperationCanceledException>();

        _esperas.Esperas.Should().HaveCount(6);
        _contexto.Transacoes.Should().OnlyContain(static transacao => !transacao.Confirmada);
    }

    [Fact(DisplayName = "Outra falha não é tentada de novo, e nada fica gravado nem no contexto")]
    public async Task Executar_OutraFalha_Propaga()
    {
        Task FalharAsync(CancellationToken cancellationToken)
        {
            Rastrear();
            throw new InvalidOperationException();
        }

        await FluentActions.Awaiting(() => _gravacao.ExecutarAsync(FalharAsync, CancellationToken.None)).Should().ThrowAsync<InvalidOperationException>();

        _contexto.Transacoes.Should().ContainSingle().Which.Confirmada.Should().BeFalse();
        _contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    // A trava está ocupada nas primeiras tentativas, que deixam uma entidade no contexto.
    private Func<CancellationToken, Task> OcupadaPor(int tentativas) => _ =>
    {
        _rastreadasNoInicio.Add(_contexto.ChangeTracker.Entries().Count());
        if (_rastreadasNoInicio.Count > tentativas)
            return Task.CompletedTask;
        Rastrear();
        throw new EsperaPelaTravaEsgotadaException(new TimeoutException());
    };

    private void Rastrear() => _contexto.ArquivosAApagar.Add(ArquivoAApagar.Agendar("chave-ficticia", _relogio.GetUtcNow()));
}
