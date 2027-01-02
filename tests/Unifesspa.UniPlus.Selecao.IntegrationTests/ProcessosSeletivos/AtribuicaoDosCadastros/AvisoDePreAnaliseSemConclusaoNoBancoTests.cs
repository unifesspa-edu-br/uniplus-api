namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

/// <summary>A rotina do aviso de pré-análise sem conclusão com o banco real. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AvisoDePreAnaliseSemConclusaoNoBancoTests(CascadingFixture fixture)
{
    private const string Finalidade = "selecao.pre-analise-sem-conclusao";

    private readonly string _daAvaliadora = $"avaliadora-{Guid.NewGuid():N}@example.org";
    private readonly string _daPresidencia = $"presidencia-{Guid.NewGuid():N}@example.org";
    private readonly ConcurrentQueue<EnviarEmail> _entreguesAoRegistro = new();

    [Fact(DisplayName = "Duas execuções em cada momento gravam um pedido por pessoa e momento, sem dado da pessoa candidata")]
    public async Task Rotina_DuasVezesEmCadaMomento_UmPedidoPorPessoaEMomento()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await PrepararCasoAsync();
        WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.HostComServicos(AnotarOsPedidos);

        await ExecutarDuasVezesAsync(host, caso, FimDoEnvio.AddHours(-47));
        await ExecutarDuasVezesAsync(host, caso, FimDoEnvio.AddHours(-23));

        EnviarEmail[] emails = [.. _entreguesAoRegistro.Where(e => e.Destinatario == _daAvaliadora || e.Destinatario == _daPresidencia)];
        Guid[] pedidos = [.. emails.Select(static e => e.MensagemId).Distinct()];
        emails.Should().HaveCount(8);
        emails.DistinctBy(static e => e.MensagemId).GroupBy(static e => e.Destinatario).Select(static g => g.Count()).Should().Equal(2, 2);
        (await ContarPedidosGravadosAsync(host, pedidos)).Should().Be(4);
        ConferirOTexto(emails, caso);
    }

    private static void ConferirOTexto(EnviarEmail[] emails, ConvocadaNaPreAnaliseDeTeste caso)
    {
        string inicio = "Há 1 cadastro(s) com a pré-análise em andamento na Banca de pré-análise documental 1, "
            + $"no processo {caso.Candidata.Processo.Identidade.Nome}.";
        emails.Should().OnlyContain(e => e.CorpoTexto.StartsWith(inicio, StringComparison.Ordinal)
            && e.CorpoTexto.Contains("O prazo termina em 10/02/2026 às 09:00 (horário de Brasília).", StringComparison.Ordinal));
        string conteudo = string.Join('\n', emails.SelectMany(static e => new[] { e.Assunto, e.CorpoTexto, e.CorpoHtml }));
        string[] daCandidata =
        [
            PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond, PersonasDeTeste.FernandaDrumond.Valor,
            "699.598.363-71", caso.Candidata.InscricaoId.ToString(), caso.ConvocacaoId.ToString(), caso.Convocado.Cadastro.ToString(),
        ];
        daCandidata.Should().OnlyContain(dado => !conteudo.Contains(dado, StringComparison.OrdinalIgnoreCase));
    }

    // Os dois envios seguidos: o segundo monta os mesmos e-mails e não grava pedido novo.
    private static async Task ExecutarDuasVezesAsync(
        WebApplicationFactory<HostAssemblyMarker> host, ConvocadaNaPreAnaliseDeTeste caso, DateTimeOffset instante)
    {
        caso.Candidata.IrPara(instante);
        (await ExecutarARotinaAsync(host)).Should().BeGreaterThanOrEqualTo(2);
        (await ExecutarARotinaAsync(host)).Should().Be(0);
    }

    private static async Task<int> ExecutarARotinaAsync(WebApplicationFactory<HostAssemblyMarker> host)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        Result<int> resultado = await escopo.ServiceProvider.GetRequiredService<ICommandBus>()
            .Send(new AvisarPreAnalisesSemConclusaoCommand(), CancellationToken.None);
        return resultado.Value;
    }

    private static async Task<int> ContarPedidosGravadosAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid[] pedidos)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<PedidoDeEmail>()
            .CountAsync(pedido => pedido.Finalidade == Finalidade && pedidos.Contains(pedido.Id));
    }

    private async Task<ConvocadaNaPreAnaliseDeTeste> PrepararCasoAsync()
    {
        ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(AvisoDePreAnaliseSemConclusaoNoBancoTests), permiteEnviarEmAnalise: false);
        using HttpResponseMessage aberto = await caso.Candidata.AbrirAsync(caso.ConvocacaoId, Habilitacao);
        string etag = (await aberto.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("eTag").GetString()!;
        await EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, etag);
        using HttpResponseMessage assumido = await caso.AssumirAsync();
        assumido.StatusCode.Should().Be(HttpStatusCode.Created, await assumido.Content.ReadAsStringAsync());
        DesignacaoNaBanca presidencia = await caso.Avaliadora.Cenario.DesignarAsync(
            new PessoaDaBanca(TestAuthHandler.DefaultIssuer, $"presidencia-{Guid.NewGuid():N}"), FuncaoNaBanca.Presidencia);
        await GravarEnderecoAsync(caso, new(TestAuthHandler.DefaultIssuer, caso.Avaliadora.Conta), _daAvaliadora);
        await GravarEnderecoAsync(caso, presidencia.Pessoa, _daPresidencia);
        return caso;
    }

    private static async Task GravarEnderecoAsync(ConvocadaNaPreAnaliseDeTeste caso, PessoaDaBanca pessoa, string endereco)
    {
        await using AsyncServiceScope escopo = caso.Candidata.Servicos.CreateAsyncScope();
        ContatoDaPessoaNoProcesso contato = ContatoDaPessoaNoProcesso.Criar(
            caso.Candidata.Processo.Id, pessoa, ContatoInformado.Criar("(94) 99999-0000", endereco).Value!);
        contato.GravarEmailInstitucional(Email.Criar(endereco).Value!);
        await escopo.ServiceProvider.GetRequiredService<IContatoDaPessoaNoProcessoRepository>().GravarAsync(contato, CancellationToken.None);
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
    }

    private void AnotarOsPedidos(IServiceCollection servicos)
    {
        Type registro = servicos.Single(static s => s.ServiceType == typeof(IRegistroDePedidosDeEmail)).ImplementationType!;
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IRegistroDePedidosDeEmail>(provedor => new RegistroQueAnota(
            (IRegistroDePedidosDeEmail)ActivatorUtilities.CreateInstance(provedor, registro), _entreguesAoRegistro)));
    }

    private sealed class RegistroQueAnota(IRegistroDePedidosDeEmail registro, ConcurrentQueue<EnviarEmail> entregues)
        : IRegistroDePedidosDeEmail
    {
        public Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct) =>
            registro.ConverterAsync(mensagens, ct);

        public Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct)
        {
            foreach (EnviarEmail email in emails)
            {
                entregues.Enqueue(email);
            }

            return registro.RegistrarAsync(emails, ct);
        }

        public Task<int> CancelarNaoIniciadosAsync(IReadOnlyCollection<Guid> pedidos, CancellationToken ct) =>
            registro.CancelarNaoIniciadosAsync(pedidos, ct);
    }
}
