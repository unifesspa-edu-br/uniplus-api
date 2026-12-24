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
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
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
        AtuacoesDaPessoaNasBancas leituraDasAtuacoes = new(t.Contexto);
        (ProcessoSeletivoRepository processos, LeituraDaDesignacao leitura) = MontarLeituraDaDesignacao(t, leituraDasAtuacoes);
        AtuacoesDaSubstitutaNasBancas atuacoes = new(processos, ExemploDeProcessoSeletivo.Registro, leituraDasAtuacoes);
        ComposicaoDaBancaRepository repositorio = new(t.Contexto, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaMaxima }));
        AutoriaDoAto autoria = new(usuario, new FakeTimeProvider(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1)));
        CifradorDeTextoSensivel cifrador = new(cifra);
        return new(acesso ?? acessoPadrao, fases, repositorio, new(atuacoes, cifrador, autoria), new(repositorio, leitura, autoria, cifrador), unidade);
    }

    internal static Task<Result> ConfirmarAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca b, DateTimeOffset instante)
    {
        (IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, IUserContext usuario, IUnitOfWork unidade) = Colaboradores(t, b);
        (_, LeituraDaDesignacao leitura) = MontarLeituraDaDesignacao(t, new AtuacoesDaPessoaNasBancas(t.Contexto));
        ConfirmacaoDaComposicaoHandler handler = new(acesso, fases, Repositorio(t, EsperaMaxima), leitura,
            new AutoriaDoAto(usuario, new FakeTimeProvider(instante)), unidade);
        return handler.Handle(new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, "portaria concorrente"), default);
    }

    private static (ProcessoSeletivoRepository, LeituraDaDesignacao) MontarLeituraDaDesignacao(
        TransacaoQueRetemBloqueios t, AtuacoesDaPessoaNasBancas leituraDasAtuacoes)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(t.Contexto);
        LeituraDaDesignacao leitura = new(processos, ExemploDeProcessoSeletivo.Registro,
            Substitute.For<IInscricaoDoSujeitoNoProcesso>(), leituraDasAtuacoes);
        return (processos, leitura);
    }

    internal static Task<Result> AnteciparAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, Guid id)
    {
        VinculosDaBanca b = c.Banca;
        (IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, _, IUnitOfWork unidade) = Colaboradores(t, b);
        AntecipacaoDoFimDaSubstituicaoHandler handler = new(acesso, fases, Repositorio(t, EsperaMaxima),
            new FakeTimeProvider(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(3)), unidade);
        return handler.Handle(new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, id), default);
    }

    internal static Task<Result> RevogarAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca b, Guid id, TimeProvider? relogio = null)
    {
        (IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, IUserContext usuario, IUnitOfWork unidade) = Colaboradores(t, b);
        RevogacaoDaDesignacaoNaBancaHandler handler = new(acesso, fases, Repositorio(t, EsperaMaxima), usuario,
            relogio ?? new FakeTimeProvider(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1)), unidade);
        return handler.Handle(new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, id), default);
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
