namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NSubstitute;

using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Messaging.Middleware;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine;

/// <summary>
/// O limite atingido sai como recusa no <see cref="Result"/>: o barramento não lança, o Wolverine não registra Error
/// e nenhum registro traz CPF, conta, e-mail ou nome. O controle — reserva não confirmada — continua lançando e
/// registrando Error, provando que o coletor enxerga o registro de falha do Wolverine.
/// </summary>
public sealed class RecusaDoLimitePeloBarramentoTests
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(90);

    private static readonly string[] DadosPessoais =
    [
        "529.982.247-25", "52998224725", "diogo.souza", "conta-da-pessoa",
        "maria@exemplo.test", "maria@instituicao.test", "Maria de Souza",
    ];

    [Fact]
    public async Task ConsultarConta_LimiteAtingido_RecusaSemErroNoBarramento()
    {
        await ComBarramentoAsync(new LimiteDeConsultasExcedido(Prazo), async (c, barramento, registros) =>
        {
            Result<ContaParaPortariaDto> resultado = await barramento.InvokeAsync<Result<ContaParaPortariaDto>>(c.Consulta(CorpoComCpf()));

            resultado.IsFailure.Should().BeTrue();
            await ConferirRecusaDoLimiteAsync(resultado.Errors, c, registros);
        });
    }

    [Fact]
    public async Task IncluirPessoa_LimiteAtingido_RecusaSemErroNoBarramento()
    {
        await ComBarramentoAsync(new LimiteDeConsultasExcedido(Prazo), async (c, barramento, registros) =>
        {
            IncluirPessoaNaPortariaCommand comando = new(c.Processo, c.Portaria.Id, new(CenarioDaConsultaPorPortaria.CpfFicticio, "(94) 99999-0000", "maria@exemplo.test", null));
            Result<PessoaIncluidaDto> resultado = await barramento.InvokeAsync<Result<PessoaIncluidaDto>>(comando);

            resultado.IsFailure.Should().BeTrue();
            await ConferirRecusaDoLimiteAsync(resultado.Errors, c, registros);
        });
    }

    [Fact]
    public async Task AtualizarEmailInstitucional_LimiteAtingido_RecusaSemErroNoBarramento()
    {
        await ComBarramentoAsync(new LimiteDeConsultasExcedido(Prazo), async (c, barramento, registros) =>
        {
            PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
            AtualizarEmailInstitucionalDaPessoaCommand comando = new(c.Processo, c.Portaria.Id, pessoa.Id, CenarioDaConsultaPorPortaria.CpfFicticio);
            Result resultado = await barramento.InvokeAsync<Result>(comando);

            resultado.IsFailure.Should().BeTrue();
            await ConferirRecusaDoLimiteAsync(resultado.Errors, c, registros);
        });
    }

    [Fact]
    public async Task ReservaNaoConfirmada_LancaExceptionERegistroDeErroPeloWolverine()
    {
        await ComBarramentoAsync(new ReservaNaoConfirmada(), async (c, barramento, registros) =>
        {
            Exception? falha = await Record.ExceptionAsync(() => barramento.InvokeAsync<Result<ContaParaPortariaDto>>(c.Consulta(CorpoComCpf())));

            falha.Should().BeAssignableTo<ContasIndisponiveisException>();
            registros.Registros.Where(e => e.Level >= LogEventLevel.Error).Should().NotBeEmpty("o controle prova que o coletor vê o registro de falha do Wolverine");
        });
    }

    private static async Task ComBarramentoAsync(
        ResultadoDaReservaDeConsulta reserva, Func<CenarioDaConsultaPorPortaria, IMessageBus, ColetorDeRegistrosDoBarramento, Task> acao)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(reserva);
        ColetorDeRegistrosDoBarramento registros = new();
        using IHost host = CriarHost(c, registros);
        await host.StartAsync();
        try
        {
            await acao(c, host.Services.GetRequiredService<IMessageBus>(), registros);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    private static async Task ConferirRecusaDoLimiteAsync(
        IReadOnlyList<FieldError> erros, CenarioDaConsultaPorPortaria c, ColetorDeRegistrosDoBarramento registros)
    {
        erros.Should().HaveCount(1).And.Contain(error => error.TempoRestante == Prazo);
        erros[0].Error.Code.Should().Be(ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido);
        await c.Limite.Received(1).ReservarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
        ConferirSemErroENemDadoPessoal(registros);
    }

    private static void ConferirSemErroENemDadoPessoal(ColetorDeRegistrosDoBarramento registros)
    {
        registros.Registros.Where(e => e.Level >= LogEventLevel.Error)
            .Should().BeEmpty("o limite atingido é recusa esperada, não falha do barramento");
        registros.Registros.Select(ConteudoDo).Should()
            .OnlyContain(conteudo => !DadosPessoais.Any(dado => conteudo.Contains(dado, StringComparison.Ordinal)));
    }

    private static string ConteudoDo(LogEvent evento) =>
        evento.RenderMessage(CultureInfo.InvariantCulture) + " " + evento.Exception?.Message + " " + string.Join(' ', evento.Properties.Values.OfType<ScalarValue>()
            .Select(valor => valor.Value?.ToString() ?? string.Empty));

    private static ReadOnlyMemory<byte> CorpoComCpf() => JsonSerializer.SerializeToUtf8Bytes(new { cpf = CenarioDaConsultaPorPortaria.CpfFicticio });

    private static IHost CriarHost(CenarioDaConsultaPorPortaria c, ColetorDeRegistrosDoBarramento registros) =>
        Host.CreateDefaultBuilder()
            .ConfigureServices(servicos =>
            {
                TrocarLoggerDeTeste(servicos, registros);
                RegistrarDependenciasDosTratadores(servicos, c);
            })
            .UseWolverine(ConfigurarBarramento)
            .Build();

    private static void TrocarLoggerDeTeste(IServiceCollection servicos, ColetorDeRegistrosDoBarramento registros)
    {
        foreach (ServiceDescriptor descriptor in servicos.Where(d => d.ServiceType == typeof(ILoggerFactory)).ToArray())
        {
            servicos.Remove(descriptor);
        }

        servicos.AddSingleton<ILoggerFactory>(_ => new SerilogLoggerFactory(
            new Serilog.LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(registros).CreateLogger(), dispose: true));
    }

    private static void RegistrarDependenciasDosTratadores(IServiceCollection servicos, CenarioDaConsultaPorPortaria c)
    {
        servicos.AddSingleton(c.Acesso);
        servicos.AddSingleton(c.DecisaoDaConsulta);
        servicos.AddSingleton(c.Busca);
        servicos.AddSingleton(c.Aproveitavel);
        servicos.AddSingleton(c.BuscaDaPessoa);
        servicos.AddSingleton(c.Conferencia);
        servicos.AddSingleton(c.Gravacao);
        servicos.AddSingleton(c.GravacaoDoContato);
        servicos.AddSingleton(c.BancasDasPessoas);
        servicos.AddSingleton(c.Dominios);
        servicos.AddSingleton(c.Portarias);
        servicos.AddSingleton(c.Contatos);
    }

    private static void ConfigurarBarramento(WolverineOptions opcoes)
    {
        opcoes.Discovery.DisableConventionalDiscovery();
        opcoes.Discovery.IncludeType<ConsultarContaParaPortariaQueryHandler>();
        opcoes.Discovery.IncludeType<IncluirPessoaNaPortariaCommandHandler>();
        opcoes.Discovery.IncludeType<AtualizarEmailInstitucionalDaPessoaCommandHandler>();
        opcoes.ServiceLocationPolicy = JasperFx.CodeGeneration.Model.ServiceLocationPolicy.NotAllowed;
        opcoes.AddCommandQueryMiddleware();
    }

    private sealed class ColetorDeRegistrosDoBarramento : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _registros = new();

        public IReadOnlyList<LogEvent> Registros => [.. _registros];

        public void Emit(LogEvent registro) => _registros.Enqueue(registro);
    }
}
