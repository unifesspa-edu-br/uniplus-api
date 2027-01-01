namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

internal static class ApoioDoBloqueioDaBanca
{
    internal static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(15);

    internal static ComposicaoDaBancaRepository Repositorio(TransacaoQueRetemBloqueios transacao, TimeSpan espera) =>
        new(transacao.Contexto, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = espera }));

    internal static IUniPlusEncryptionService Cifra()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(default!, default!, default).ReturnsForAnyArgs(new byte[] { 1, 2, 3 });
        return cifra;
    }

    internal static RegistroDaSubstituicaoNaBancaHandler MontarRegistro(TransacaoQueRetemBloqueios t,
        RegistrarSubstituicaoNaBancaCommand comando, IUniPlusEncryptionService cifra, IVerificadorDeAcesso? acesso = null)
    {
        VinculosDaBanca banca = VinculosDaBanca.From(comando.FaseId, comando.BancaId, comando.EtapaId).Value!;
        (IVerificadorDeAcesso acessoPadrao, IUnidadeDasBancasNaVersaoVigente fases, IUserContext usuario, IUnitOfWork unidade) = Colaboradores(t, banca);
        LeituraDaDesignacao leitura = MontarLeituraDaDesignacao(t);
        AtuacoesDaSubstitutaNasBancas atuacoes = new(new AtuacoesDaPessoaNasBancas(t.Contexto), leitura);
        ComposicaoDaBancaRepository repositorio = new(t.Contexto, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaMaxima }));
        AutoriaDoAto autoria = new(usuario, new FakeTimeProvider(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1)));
        CifradorDeTextoSensivel cifrador = new(cifra);
        EscolhaNaPortaria escolhas = MontarEscolha(t);
        ImpedimentoDaSubstituta impedimento = MontarImpedimento(t, cifra, repositorio, usuario);
        return new(MontarAbertura(t, acesso ?? acessoPadrao, fases), repositorio, new(atuacoes, cifrador, autoria, escolhas, impedimento),
            new(leitura, autoria, cifrador, escolhas, impedimento), unidade);
    }

    private static ImpedimentoDaSubstituta MontarImpedimento(TransacaoQueRetemBloqueios t, IUniPlusEncryptionService cifra,
        ComposicaoDaBancaRepository composicoes, IUserContext usuario)
    {
        MontagemDaAtuacaoNoJulgamento montagem = new(
            new(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()),
            new(Substitute.For<IPrazoDeRecursoRepository>(), Substitute.For<IReexamesDosRecursos>()), composicoes,
            Substitute.For<IDesignacoesDeQuemAvaliaRepository>(),
            new(Substitute.For<IMotivoDeDecisaoDoProcessoRepository>(), Substitute.For<IOrigemDoResultadoContestado>()), usuario,
            new(Substitute.For<IAvaliacoesDaConvocacaoRepository>(), Substitute.For<IResultadosDasAvaliacoesRepository>(),
                Substitute.For<IConvocacaoReader>(), Substitute.For<IAgendaDasBancasRepository>()));
        return new(new JulgamentosDeRecursoRepository(t.Contexto, cifra, Substitute.For<IUniPlusBlindIndexService>()), montagem);
    }

    internal static async Task<Result> ConfirmarAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca b, DateTimeOffset instante,
        IVerificadorDeAcesso? acesso = null)
    {
        (IVerificadorDeAcesso acessoPadrao, IUnidadeDasBancasNaVersaoVigente fases, IUserContext usuario, IUnitOfWork unidade) = Colaboradores(t, b);
        LeituraDaDesignacao leitura = MontarLeituraDaDesignacao(t);
        ConfirmacaoDaComposicaoHandler handler = new(MontarAbertura(t, acesso ?? acessoPadrao, fases), leitura,
            new PortariaDeDesignacaoRepository(t.Contexto, Options.Create(new TravaDoProcessoOptions())),
            new AutoriaDoAto(usuario, new FakeTimeProvider(instante)), unidade);
        return (await handler.Handle(new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId), default)).Resposta;
    }

    internal static EscolhaNaPortaria MontarEscolha(TransacaoQueRetemBloqueios t) =>
        new(new PortariaDeDesignacaoRepository(t.Contexto, Options.Create(new TravaDoProcessoOptions())), new TermoAssinadoDaBancaRepository(t.Contexto));

    internal static ComposicaoDaBancaSobTrava MontarAbertura(TransacaoQueRetemBloqueios t, IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases)
    {
        ComposicaoDaBancaRepository repositorio = Repositorio(t, EsperaMaxima);
        return new(acesso, fases, new BloqueioDasBancasParalelas(MontarLeituraDaDesignacao(t), repositorio), repositorio,
            new CadastroDaBancaRepository(t.Contexto));
    }

    internal static LeituraDaDesignacao MontarLeituraDaDesignacao(TransacaoQueRetemBloqueios t) =>
        new(ProcessoSeletivoRepositoryDeTeste.Criar(t.Contexto), ExemploDeProcessoSeletivo.Registro, Substitute.For<IInscricaoDoSujeitoNoProcesso>(),
            new AtuacoesDaPessoaNasBancas(t.Contexto), new CadastroDaBancaRepository(t.Contexto));

    /// <summary>Permite o acesso às operações só quando todas as participantes chegaram até ele.</summary>
    internal static IVerificadorDeAcesso AcessoSincronizado(int participantes)
    {
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        InicioSimultaneoDeTeste inicio = new(participantes);
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(async _ =>
        {
            await inicio.AguardarOsOutrosAsync().WaitAsync(EsperaMaxima);
            return ResultadoDoAcesso.Permitido;
        });
        return acesso;
    }

    internal static async Task<Result> AnteciparAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, Guid id)
    {
        VinculosDaBanca b = c.Banca;
        (IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, _, IUnitOfWork unidade) = Colaboradores(t, b);
        AntecipacaoDoFimDaSubstituicaoHandler handler = new(MontarAbertura(t, acesso, fases),
            new FakeTimeProvider(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(3)), unidade);
        return (await handler.Handle(new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, id), default)).Resposta;
    }

    internal static async Task<Result> RevogarAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca b, Guid id, TimeProvider? relogio = null)
    {
        (IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, IUserContext usuario, IUnitOfWork unidade) = Colaboradores(t, b);
        RevogacaoDaDesignacaoNaBancaHandler handler = new(MontarAbertura(t, acesso, fases), usuario,
            relogio ?? new FakeTimeProvider(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1)), unidade);
        return (await handler.Handle(new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, id), default)).Resposta;
    }

    internal static IntegrantesNaComposicaoHandler MontarIntegrantes(TransacaoQueRetemBloqueios t, VinculosDaBanca b)
    {
        (IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, _, IUnitOfWork unidade) = Colaboradores(t, b);
        return new(MontarAbertura(t, acesso, fases), Repositorio(t, EsperaMaxima), Substitute.For<IInscricaoDoSujeitoNoProcesso>(),
            MontarLeituraDaDesignacao(t), MontarEscolha(t), unidade);
    }

    internal static (IVerificadorDeAcesso, IUnidadeDasBancasNaVersaoVigente, IUserContext, IUnitOfWork) Colaboradores(TransacaoQueRetemBloqueios t, VinculosDaBanca b)
    {
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        IUnidadeDasBancasNaVersaoVigente fases = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        fases.DaEtapaAsync(default, default, default).ReturnsForAnyArgs(new UnidadeDaFase(b.FaseId, Guid.NewGuid()));
        fases.DaFaseAsync(default, default, default).ReturnsForAnyArgs(new UnidadeDaFase(b.FaseId, Guid.NewGuid()));
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns("emissor");
        usuario.UserId.Returns("conta");
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(info => t.Contexto.SaveChangesAsync(info.Arg<CancellationToken>()));
        unidade.When(u => u.DescartarAlteracoesNaoSalvas()).Do(_ => t.Contexto.ChangeTracker.Clear());
        return (acesso, fases, usuario, unidade);
    }

    internal static int PidDoBackend(UniPlusDbContext contexto) =>
        ((NpgsqlConnection)contexto.Database.GetDbConnection()).ProcessID;

    internal static async Task AguardarBloqueioAsync(string conexaoDoBanco, UniPlusDbContext contexto, int intervaloEmMilissegundos = 25, int? pidBloqueador = null)
    {
        int identificador = PidDoBackend(contexto);
        await SessaoEsperandoBloqueio.AguardarAsync(conexaoDoBanco, identificador, intervaloEmMilissegundos, pidBloqueador);
    }

    internal static Task<ComposicaoDaBanca?> ObterParaAlterarComposicaoEmMontagemAsync(ComposicaoDaBancaRepository repositorio, ProcessoSeletivo processo) =>
        repositorio.ObterParaAlterarComposicaoEmMontagemAsync(processo.Id, processo.CronogramaFases.Single().Id, null, CenarioDeDesignacaoEmBanca.Banca(processo), default);
}
