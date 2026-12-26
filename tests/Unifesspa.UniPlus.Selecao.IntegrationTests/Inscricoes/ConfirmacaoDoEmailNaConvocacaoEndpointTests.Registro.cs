namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Wolverine;

public sealed partial class ConfirmacaoDoEmailNaConvocacaoEndpointTests
{
    private static readonly byte[] Resumo = [1, 2, 3];

    [Fact(DisplayName = "O pedido, o envio que falha e as confirmações não deixam o código nem o endereço no registro")]
    public async Task CodigoEEndereco_NaoVaoParaORegistro()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(CodigoEEndereco_NaoVaoParaORegistro));
        await using CandidataInscritaDeTeste descartada = candidata;
        EmailsPedidos emails = new() { SemEntrega = true };
        LogsCapturados logs = new();
        WebApplicationFactory<HostAssemblyMarker> host = HostQueCapturaORegistro(candidata, emails, logs);
        using HttpClient cliente = host.CreateClient();

        (string codigo, FalhaNoEnvioDeEmailException falha) =
            await PedirFalharAEntregaEConfirmarAsync((candidata, convocacao, cliente, emails), host);

        string registrado = string.Join('\n', logs.Mensagens) + falha;
        registrado.Should().Contain("confirmacao-do-email", "a captura precisa ter alcançado os pedidos")
            .And.Contain("Falha ao enviar e-mail", "e a entrega que falhou")
            .And.NotContain(codigo).And.NotContain(NoGmail);
    }

    [Fact(DisplayName = "A limpeza de duas cópias apaga só o resumo vencido, e o pedido continua a contar no limite")]
    public async Task ResumoVencido_EApagado()
    {
        (CandidataInscritaDeTeste candidata, _) = await ConvocadaAsync(nameof(ResumoVencido_EApagado));
        await using CandidataInscritaDeTeste descartada = candidata;
        // Instantes muito anteriores aos dos outros testes: só os códigos daqui vencem até o instante conferido.
        DateTimeOffset agora = new(2000, 1, 2, 0, 0, 0, TimeSpan.Zero);
        await GravarUmVencidoUmConfirmadoEUmValidoAsync(candidata, agora);

        int[] apagados = await Task.WhenAll(ApagarResumosAsync(agora), ApagarResumosAsync(agora));

        apagados.Sum().Should().Be(1);
        ConferirQueSoOResumoVencidoSaiu([.. (await PedidosAsync(candidata)).OrderBy(static c => c.Numero)], agora);
    }

    [Fact(DisplayName = "A limpeza que roda no meio da conferência do código certo não a atrapalha")]
    public async Task Confirmar_ComALimpezaNoMeio()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Confirmar_ComALimpezaNoMeio));
        await using CandidataInscritaDeTeste descartada = candidata;
        EmailsPedidos emails = new();
        LimpezaNoMeio limpeza = new();
        using HttpClient cliente = HostComLimpezaNoMeio(candidata, emails, limpeza).CreateClient();
        await SalvarOEnderecoAsync(candidata, convocacao);
        await LerAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, cliente));
        await ProgramarALimpezaDoCodigoEmAbertoAsync(candidata, limpeza);
        JsonElement confirmado = await LerAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, emails.Codigo(), cliente));

        limpeza.Apagados.Should().BePositive("a limpeza precisa ter alcançado o código antes de a conferência gravar");
        Situacao(confirmado).Should().Be("CONFIRMADO");
        ConfirmacaoDoEmailDaBanca gravada = (await PedidosAsync(candidata)).Should().ContainSingle().Which;
        (gravada.ConfirmadoEm is null, gravada.CodigoResumo).Should().Be((false, (byte[]?)null));
    }

    // Cada chamada faz o papel de uma cópia da API: escopo e conexão próprios.
    private async Task<int> ApagarResumosAsync(DateTimeOffset agora)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<IConfirmacaoDoEmailDaBancaRepository>()
            .ApagarResumosVencidosAsync(agora, CancellationToken.None);
    }

    private static WebApplicationFactory<HostAssemblyMarker> HostQueCapturaORegistro(
        CandidataInscritaDeTeste candidata, EmailsPedidos emails, LogsCapturados logs) => candidata.HostComServicos(servicos =>
        {
            ComPedido(servicos, "OPCIONAL", emails);
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)));
        });

    private static async Task<(string Codigo, FalhaNoEnvioDeEmailException Falha)> PedirFalharAEntregaEConfirmarAsync(
        (CandidataInscritaDeTeste Candidata, Guid Convocacao, HttpClient Cliente, EmailsPedidos Emails) quem,
        WebApplicationFactory<HostAssemblyMarker> host)
    {
        await LerAsync(quem.Candidata.PedirCodigoDoEmailAsync(quem.Convocacao, Habilitacao, NoGmail, quem.Cliente));
        string codigo = quem.Emails.Codigo();
        FalhaNoEnvioDeEmailException falha = await EntregarComFalhaAsync(host, quem.Emails.Ultimo);
        await ConferirCodigoIncorretoAsync(
            quem.Candidata.ConfirmarEmailAsync(quem.Convocacao, Habilitacao, Errado(codigo), quem.Cliente));
        await LerAsync(quem.Candidata.ConfirmarEmailAsync(quem.Convocacao, Habilitacao, codigo, quem.Cliente));
        return (codigo, falha);
    }

    private static Task<int> GravarUmVencidoUmConfirmadoEUmValidoAsync(CandidataInscritaDeTeste candidata, DateTimeOffset agora)
    {
        Guid convocacao = Guid.CreateVersion7();
        ConfirmacaoDoEmailDaBanca confirmado = Codigo(candidata, convocacao, 2, agora.AddHours(-1));
        confirmado.Conferir(Resumo, agora.AddHours(-1));
        return candidata.ConsultarAsync(db =>
        {
            db.AddRange(Codigo(candidata, convocacao, 1, agora.AddHours(-1)), confirmado, Codigo(candidata, convocacao, 3, agora));
            return db.SaveChangesAsync();
        });
    }

    private static void ConferirQueSoOResumoVencidoSaiu(List<ConfirmacaoDoEmailDaBanca> gravados, DateTimeOffset agora)
    {
        gravados.Select(static c => c.CodigoResumo is null).Should().Equal(true, true, false);
        gravados.Select(static c => c.EnviadoEm).Should().Equal(agora.AddHours(-1), agora.AddHours(-1), agora);
        gravados[1].ConfirmadoEm.Should().Be(agora.AddHours(-1));
        new CodigosDoEmailDaConvocacao(gravados).ProximoPedidoAPartirDe(agora, TimeSpan.Zero, limiteEm24Horas: 3)
            .Should().NotBeNull("os pedidos sem resumo continuam contando no limite de 24 horas");
    }

    // O resumo do código digitado é trocado por um que roda a limpeza antes de responder.
    private static WebApplicationFactory<HostAssemblyMarker> HostComLimpezaNoMeio(
        CandidataInscritaDeTeste candidata, EmailsPedidos emails, LimpezaNoMeio limpeza) => candidata.HostComServicos(servicos =>
        {
            ComPedido(servicos, "OPCIONAL", emails);
            Type resumo = servicos.Single(static s => s.ServiceType == typeof(IResumoDoCodigoDoEmail)).ImplementationType!;
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IResumoDoCodigoDoEmail>(provedor => new ResumoComLimpezaNoMeio(
                (IResumoDoCodigoDoEmail)ActivatorUtilities.CreateInstance(provedor, resumo), limpeza)));
        });

    // Uma cópia com o relógio adiantado: para ela o código já venceu, e a limpeza alcança o que está em conferência.
    private async Task ProgramarALimpezaDoCodigoEmAbertoAsync(CandidataInscritaDeTeste candidata, LimpezaNoMeio limpeza)
    {
        DateTimeOffset venceEm = (await PedidosAsync(candidata))[0].VenceEm;
        limpeza.Antes = async () => limpeza.Apagados = await ApagarResumosAsync(venceEm);
    }

    private static ConfirmacaoDoEmailDaBanca Codigo(
        CandidataInscritaDeTeste candidata, Guid convocacao, int numero, DateTimeOffset enviadoEm) =>
        ConfirmacaoDoEmailDaBanca.Pedir(Guid.CreateVersion7(),
            new PedidoDeCodigoDoEmail(candidata.InscricaoId, convocacao, numero, NoGmail, Guid.CreateVersion7()),
            Resumo, new ValidadeDoCodigoDoEmail(enviadoEm, TimeSpan.FromMinutes(15), 5));

    // O servidor de e-mail que recusa repetindo o destinatário e o texto na resposta.
    private static async Task<FalhaNoEnvioDeEmailException> EntregarComFalhaAsync(
        WebApplicationFactory<HostAssemblyMarker> host, EnviarEmail email)
    {
        ITransporteDeEmail transporte = Substitute.For<ITransporteDeEmail>();
        transporte.EnviarAsync(Arg.Any<EnviarEmail>(), Arg.Any<Func<Task>>(), Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(chamada => throw new InvalidOperationException(
                $"451 recusado para {chamada.Arg<EnviarEmail>().Destinatario}: {chamada.Arg<EnviarEmail>().CorpoTexto}"));
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        EntregaDeEmail entrega = ActivatorUtilities.CreateInstance<EntregaDeEmail>(escopo.ServiceProvider, transporte);
        CatalogoDeFinalidadesDeEmail catalogo = escopo.ServiceProvider.GetRequiredService<CatalogoDeFinalidadesDeEmail>();

        Func<Task> envio = () => entrega.Handle(
            new EntregarEmail(email.MensagemId, email.Finalidade), new Envelope { Attempts = 1 }, catalogo,
            escopo.ServiceProvider.GetRequiredService<IOptions<EmailSmtpOptions>>(),
            escopo.ServiceProvider.GetRequiredService<ControleDeEnviosDeEmail>(), CancellationToken.None);

        return (await envio.Should().ThrowAsync<FalhaNoEnvioDeEmailException>()).Which;
    }

    private sealed class LimpezaNoMeio
    {
        public Func<Task> Antes { get; set; } = static () => Task.CompletedTask;

        public int Apagados { get; set; }
    }

    // A conferência resume o código digitado depois de ler os pedidos e antes de gravar o resultado.
    private sealed class ResumoComLimpezaNoMeio(IResumoDoCodigoDoEmail resumo, LimpezaNoMeio limpeza) : IResumoDoCodigoDoEmail
    {
        public async Task<byte[]> ResumirAsync(Guid confirmacaoId, string codigo, CancellationToken cancellationToken = default)
        {
            await limpeza.Antes();
            return await resumo.ResumirAsync(confirmacaoId, codigo, cancellationToken);
        }
    }
}
