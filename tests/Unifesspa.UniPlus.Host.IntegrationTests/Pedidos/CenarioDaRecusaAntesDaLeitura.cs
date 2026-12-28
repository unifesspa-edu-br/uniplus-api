namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class CenarioDaRecusaAntesDaLeitura
{
    private static readonly DateTimeOffset Instante = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
    internal static readonly TimeProvider Relogio = new RelogioFixo(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Identidade Executor = new(TestAuthHandler.DefaultIssuer, "executor-do-teste", "Executor do teste");

    internal static HttpClient Cliente(HttpClient cliente, PedidosDeConcessaoTestBase.Persona pessoa)
    {
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        cliente.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, pessoa.ContaId.ToString());
        cliente.DefaultRequestHeaders.Add(TestAuthHandler.NameHeader, pessoa.Nome);
        cliente.DefaultRequestHeaders.Add(TestAuthHandler.EmailHeader, pessoa.Email);
        cliente.DefaultRequestHeaders.Add(TestAuthHandler.EmailVerifiedHeader, "true");
        return cliente;
    }

    internal static async Task<Guid> ConcederAsync(IServiceProvider servicos, PedidosDeConcessaoTestBase.Persona pessoa)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Perfil perfil = (await escopo.ServiceProvider.GetRequiredService<IConcessaoRepository>().ObterParaConcederAsync(PerfisDeSistema.GestorDeAcessosId))!;
        Concessao concessao = MontarConcessao(escopo.ServiceProvider, perfil, pessoa, new OrigemDaConcessao(TipoDeOrigem.Pedido, Guid.NewGuid()));
        banco.Concessoes.Add(concessao);
        await banco.SaveChangesAsync();
        return concessao.Id;
    }

    private static Concessao MontarConcessao(IServiceProvider servicos, Perfil perfil, PedidosDeConcessaoTestBase.Persona pessoa, OrigemDaConcessao origem) =>
        ConcessaoBuilder.DoPerfil(perfil, servicos.GetRequiredService<ICatalogoDePermissoesConsultavel>())
            .Para(PedidosDeConcessaoTestBase.IdentidadeDe(pessoa), pessoa.Email).NaInstituicao()
            .ConcedidaPor(Executor).DaOrigem(origem).Em(Instante).Construir();

    internal static async Task<Guid> InstalarGestoresAsync(IServiceProvider servicos, PedidosDeConcessaoTestBase.Persona primeiroGestor, PedidosDeConcessaoTestBase.Persona segundoGestor)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Instalacao instalacao = CriarInstalacao(primeiroGestor, segundoGestor);
        Perfil perfil = (await escopo.ServiceProvider.GetRequiredService<IConcessaoRepository>().ObterParaConcederAsync(PerfisDeSistema.GestorDeAcessosId))!;
        OrigemDaConcessao origem = new(TipoDeOrigem.Instalacao, instalacao.Id);
        banco.Instalacoes.Add(instalacao);
        banco.Concessoes.Add(MontarConcessao(escopo.ServiceProvider, perfil, primeiroGestor, origem));
        banco.Concessoes.Add(MontarConcessao(escopo.ServiceProvider, perfil, segundoGestor, origem));
        await banco.SaveChangesAsync();
        return instalacao.Id;
    }

    private static Instalacao CriarInstalacao(PedidosDeConcessaoTestBase.Persona primeiroGestor, PedidosDeConcessaoTestBase.Persona segundoGestor)
    {
        IdentidadeInformada[] gestores = [Informar(primeiroGestor), Informar(segundoGestor)];
        Instalacao instalacao = Instalacao.Iniciar(Executor, gestores, TestAuthHandler.DefaultIssuer, "SIPAC 123/2025", 100, Instante).Value!;
        instalacao.ConfirmarDocumento("\"etag\"").IsSuccess.Should().BeTrue();
        instalacao.RegistrarDocumentoVerificado(new string('a', 64), Instante).Should().BeTrue();
        instalacao.EnviarCodigo([1, 2, 3], Instante).IsSuccess.Should().BeTrue();
        instalacao.Confirmar(Instante);
        return instalacao;
    }

    private static IdentidadeInformada Informar(PedidosDeConcessaoTestBase.Persona pessoa) =>
        new(TestAuthHandler.DefaultIssuer, pessoa.ContaId.ToString(), pessoa.Email, pessoa.Nome);

    internal static async Task PublicarTermoAsync(IServiceProvider servicos)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ITermoDeConfidencialidadeRepository termos = escopo.ServiceProvider.GetRequiredService<ITermoDeConfidencialidadeRepository>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        (TermoDeConfidencialidade termo, VersaoDoTermoDeConfidencialidade? vigente) = await termos.ObterParaPublicarAsync();
        ConteudoDoTermo conteudo = ConteudoDoTermo.Criar(TermoNoHostDeTeste.Texto("teste"), TermoNoHostDeTeste.Ato, true,
            escopo.ServiceProvider.GetRequiredService<IConferenciaDoTextoFormatado>()).Value!;
        VersaoDoTermoDeConfidencialidade versao = termo.Publicar(conteudo, Executor, vigente, vigente?.Id, Instante).Value!;
        await termos.AdicionarVersaoAsync(versao);
        await banco.SaveChangesAsync();
        await transacao.CommitAsync();
    }

    internal static async Task<(Guid Pedido, Guid Perfil, Guid Unidade)> CriarPedidoAsync(IServiceProvider servicos)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ICatalogoDePermissoesConsultavel catalogo = escopo.ServiceProvider.GetRequiredService<ICatalogoDePermissoesConsultavel>();
        Perfil perfil = PerfisDeTeste.Vigente($"Perfil de teste {Guid.NewGuid():N}", "Perfil para teste.", ["teste:inscricoes:operar"], catalogo);
        Unidade unidade = CriarUnidade();
        PedidoDeConcessao pedido = MontarPedido(escopo.ServiceProvider, perfil, unidade.Id);
        banco.Perfis.Add(perfil);
        banco.Unidades.Add(unidade);
        banco.Pedidos.Add(pedido);
        await banco.SaveChangesAsync();
        return (pedido.Id, perfil.Id, unidade.Id);
    }

    private static Unidade CriarUnidade()
    {
        string sufixo = Guid.NewGuid().ToString("N")[..8];
        return Unidade.Criar($"Centro de Estudos {sufixo}", new IdentificadoresDaUnidade($"ceps-{sufixo}", $"C{sufixo}".ToUpperInvariant(), $"PD{sufixo}".ToUpperInvariant(), null),
            CidadeDaUnidade.Nenhuma, new VigenciaDaUnidade(new DateOnly(2020, 1, 1), null), null, TipoUnidade.Centro, true).Value!;
    }

    private static PedidoDeConcessao MontarPedido(IServiceProvider servicos, Perfil perfil, Guid unidade)
    {
        PedidosDeConcessaoTestBase.Persona solicitante = new("solicitante.recusa", "Solicitante Recusa", "solicitante.recusa@uniplus-test.local");
        PessoaNoToken pessoa = new(PedidosDeConcessaoTestBase.IdentidadeDe(solicitante), solicitante.Nome, solicitante.Email, true);
        ResultadoDaCriacaoDoPedido resultado = CriacaoDoPedido.Criar(new PartesDoPedido(pessoa, null), perfil, EscopoDaConcessao.DaUnidade(unidade),
            new DeclaracaoDoPedido(PedidosDeConcessaoTestBase.Justificativa), servicos.GetRequiredService<IDominiosInstitucionais>(),
            servicos.GetRequiredService<ICatalogoDePermissoesConsultavel>(), Instante);
        resultado.IsSuccess.Should().BeTrue();
        PedidoDeConcessao pedido = resultado.Value!;
        pedido.FixarTermo(new TermoNaCriacao(null, null, false), Instante).IsSuccess.Should().BeTrue();
        pedido.Andamento.Situacao.Should().Be(SituacaoDoPedido.AguardandoGestor);
        return pedido;
    }

    internal static async Task<SituacaoDoPedido> SituacaoAsync(IServiceProvider servicos, Guid pedido)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        return (await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Pedidos.AsNoTracking().SingleAsync(p => p.Id == pedido)).Andamento.Situacao;
    }

    internal static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, corpo);
        corpo.Should().Contain("uniplus.auth.aceite_do_termo_de_confidencialidade_pendente");
    }
}
