namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ContasPorCpf;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// Os casos de uso da portaria sobre uma transação que retém os bloqueios, com o banco real. Só a decisão de acesso, o login,
/// o provedor de identidade, o contador de consultas, o registro restrito e a cifra são simulados.
/// </summary>
internal static class ApoioDaPortariaConcorrente
{
    internal static string CpfFicticio => PersonasDeTeste.FernandaDrumond.Valor;

    internal static ContaEncontrada ContaDe(string contaId) =>
        new("emissor", contaId, "Maria de Souza Ficticia", "maria.ficticia@instituicao.test");

    internal static RetirarPessoaDaPortariaCommandHandler Retirada(TransacaoQueRetemBloqueios t)
    {
        PortariaDeDesignacaoRepository portarias = Portarias(t.Contexto);
        TermoAssinadoDaBancaRepository termos = new(t.Contexto);
        RetiradaDaPessoa retirada = new(new AtuacoesDaPessoaNasBancas(t.Contexto), portarias, termos, Contatos(t), Autoria());
        return new(Acesso(t), Processos(t), portarias, Bancas(t), retirada, Unidade(t));
    }

    internal static AlterarContatoDaPessoaCommandHandler AlteracaoDeContato(TransacaoQueRetemBloqueios t) =>
        new(Acesso(t), Contatos(t), new(Portarias(t.Contexto), Contatos(t), Unidade(t)));

    internal static AtualizarEmailInstitucionalDaPessoaCommandHandler AtualizacaoDeEmail(TransacaoQueRetemBloqueios t, string contaId)
    {
        IRegistroDaConsultaDeConta registro = Substitute.For<IRegistroDaConsultaDeConta>();
        BuscaDeContaRegistrada contas = new(new LimiteDeConsultasSimulado(), new ContasPorCpfSimulado { Conta = ContaDe(contaId) }, registro);
        return new(Acesso(t), new(Acesso(t), Portarias(t.Contexto), Verificador(), registro),
            new(contas, registro, Dominios()), new(Portarias(t.Contexto), Contatos(t), Unidade(t)), Contatos(t), Bancas(t));
    }

    private static BancasDasPessoasDaPortaria Bancas(TransacaoQueRetemBloqueios t) =>
        new(new AtuacoesDaPessoaNasBancas(t.Contexto), new CadastroDaBancaRepository(t.Contexto), TimeProvider.System);

    internal static CadastrarPortariaCommandHandler Cadastro(TransacaoQueRetemBloqueios t) =>
        new(Acesso(t), Processos(t), Portarias(t.Contexto), Unidade(t), TimeProvider.System, new ResolvedorFusoDeTeste());

    internal static AlterarPortariaCommandHandler Alteracao(TransacaoQueRetemBloqueios t) =>
        new(Acesso(t), Processos(t), Portarias(t.Contexto), Unidade(t), TimeProvider.System, new ResolvedorFusoDeTeste());

    internal static IncluirPessoaNaPortariaCommandHandler Inclusao(TransacaoQueRetemBloqueios t, string contaId)
    {
        PortariaDeDesignacaoRepository portarias = Portarias(t.Contexto);
        TermoAssinadoDaBancaRepository termos = new(t.Contexto);
        IRegistroDaConsultaDeConta registro = Substitute.For<IRegistroDaConsultaDeConta>();
        AcessoDaConsultaPorPortaria consulta = new(Acesso(t), portarias, Verificador(), registro);
        BuscaDeContaRegistrada contas = new(
            new LimiteDeConsultasSimulado(), new ContasPorCpfSimulado { Conta = ContaDe(contaId) }, registro);
        ConferenciaDaInclusao conferencia = new(Processos(t), portarias, termos, new TermoAproveitavel(portarias, termos), Acesso(t), Autoria());
        GravacaoDaInclusao gravacao = new(portarias, Contatos(t), Autoria(), Unidade(t));
        return new(consulta, new BuscaDaPessoaAIncluir(contas, registro, Dominios()), conferencia, gravacao);
    }

    internal static Task<PortariaDeDesignacao> LerAsync(UniPlusDbContext contexto, Guid portariaId)
    {
        contexto.ChangeTracker.Clear();
        return contexto.Set<PortariaDeDesignacao>().AsNoTracking().Include(p => p.Analises).Include(p => p.Pessoas)
            .SingleAsync(p => p.Id == portariaId);
    }

    /// <summary>Um arquivo já aberto para envio nesta portaria, ainda sem pessoa.</summary>
    internal static async Task<TermoEnviadoNaInclusao> TermoAbertoAsync(UniPlusDbContext contexto, PortariaDeDesignacao portaria)
    {
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.IniciarPendente(new(
            portaria.ProcessoSeletivoId, portaria.Id, 100, DateTimeOffset.UtcNow.AddHours(1), new("emissor", "unidade"))).Value!;
        contexto.Add(termo);
        await contexto.SaveChangesAsync();
        return new(termo.Id, "etiqueta");
    }

    internal static PortariaDeDesignacaoRepository Portarias(UniPlusDbContext contexto) =>
        new(contexto, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = ApoioDoBloqueioDaBanca.EsperaMaxima }));

    private static ProcessoSeletivoRepository Processos(TransacaoQueRetemBloqueios t) =>
        ProcessoSeletivoRepositoryDeTeste.Criar(t.Contexto);

    private static ContatoDaPessoaNoProcessoRepository Contatos(TransacaoQueRetemBloqueios t) =>
        new(t.Contexto, Cifra());

    // Cifra que depende do texto recebido: contato novo tem de mudar a linha gravada.
    private static IUniPlusEncryptionService Cifra()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(default!, default!, default).ReturnsForAnyArgs(chamada => chamada.ArgAt<byte[]>(1).Reverse().ToArray());
        return cifra;
    }

    private static AcessoAsPortarias Acesso(TransacaoQueRetemBloqueios t) =>
        new(Verificador(), Unidades(), new ConfiguracaoVigenteDoProcesso(Processos(t), ExemploDeProcessoSeletivo.Registro),
            Portarias(t.Contexto), TimeProvider.System);

    private static IVerificadorDeAcesso Verificador()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.PodeAsync(default!, default!, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => DecisaoDeAcessoDeTeste.Tomada(
            ResultadoDoAcesso.Permitido, chamada.Arg<PermissionRequirement>(), chamada.ArgAt<ResourceContext?>(1)));
        return verificador;
    }

    private static IUnidadeDasBancasNaVersaoVigente Unidades()
    {
        IUnidadeDasBancasNaVersaoVigente unidades = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        unidades.DaFaseAsync(default, default, default).ReturnsForAnyArgs(
            chamada => new UnidadeDaFase(chamada.ArgAt<Guid>(1), UnidadesDeTeste.Ceps.OrigemId));
        unidades.DaEtapaAsync(default, default, default).ReturnsForAnyArgs(new UnidadeDaFase(Guid.NewGuid(), UnidadesDeTeste.Ceps.OrigemId));
        return unidades;
    }

    private static IDominiosInstitucionais Dominios()
    {
        IDominiosInstitucionais dominios = Substitute.For<IDominiosInstitucionais>();
        dominios.Contem("instituicao.test").Returns(true);
        return dominios;
    }

    private static AutoriaDoAto Autoria()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.IsAuthenticated.Returns(true);
        usuario.Issuer.Returns("emissor");
        usuario.UserId.Returns("unidade");
        return new(usuario, TimeProvider.System);
    }

    private static IUnitOfWork Unidade(TransacaoQueRetemBloqueios t)
    {
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .Returns(info => t.Contexto.SaveChangesAsync(info.Arg<CancellationToken>()));
        unidade.When(u => u.DescartarAlteracoesNaoSalvas()).Do(_ => t.Contexto.ChangeTracker.Clear());
        return unidade;
    }
}
