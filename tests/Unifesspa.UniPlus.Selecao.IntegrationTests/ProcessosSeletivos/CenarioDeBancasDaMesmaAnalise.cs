namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>
/// Um processo publicado com a banca de entrevista da etapa, que tem um titular na presidência, e as que a unidade cadastra ao lado dela;
/// a mesma pessoa preside todas.
/// </summary>
internal sealed class CenarioDeBancasDaMesmaAnalise : IAsyncDisposable
{
    /// <summary>Um dia em que a pessoa atua em todas as bancas, quando elas trabalham.</summary>
    internal static readonly DateTimeOffset Dia = CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(5);

    private CenarioDeBancasDaMesmaAnalise(CenarioDeDesignacaoParaAutorizacao processo, VinculosDaBanca doEdital) =>
        (Processo, DoEdital) = (processo, doEdital);

    // Cada designação guarda a sua própria instância: o contexto não aceita a mesma em duas linhas.
    private static PessoaDaBanca Pessoa => new("emissor", "preside-varias");

    internal CenarioDeDesignacaoParaAutorizacao Processo { get; }

    internal VinculosDaBanca DoEdital { get; }

    internal static async Task<CenarioDeBancasDaMesmaAnalise> CriarAsync(ProcessoSeletivoDbFixture fixture)
    {
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        return new(processo, await processo.BancaDaEtapaAsync());
    }

    internal static PeriodoDeTrabalhoInformado Horas(int inicio, int fim) => new(null, Dia.AddHours(inicio), Dia.AddHours(fim));

    /// <summary>Dá os períodos à banca do edital.</summary>
    internal async Task DarHorarioABancaDoEditalAsync(params PeriodoDeTrabalhoInformado[] periodos)
    {
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(await IdentidadeDaBancaDoEditalAsync());
        cadastro.Alterar(Dados(periodos), CenarioDeDesignacaoParaAutorizacao.Presidente, CenarioDeDesignacaoParaAutorizacao.Inicio).IsSuccess.Should().BeTrue();
        Processo.Contexto.Add(cadastro);
        await Processo.Contexto.SaveChangesAsync();
    }

    /// <summary>Cadastra uma banca ao lado da do edital, com os períodos dados.</summary>
    internal async Task<VinculosDaBanca> CadastrarAsync(params PeriodoDeTrabalhoInformado[] periodos)
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.CadastrarAoLadoDe(await IdentidadeDaBancaDoEditalAsync());
        new CadastroDaBancaRepository(Processo.Contexto).Adicionar(banca, CadastroDaBanca.Cadastrar(
            banca, Dados(periodos), CenarioDeDesignacaoParaAutorizacao.Presidente, CenarioDeDesignacaoParaAutorizacao.Inicio).Value!);
        await Processo.Contexto.SaveChangesAsync();
        return VinculosDaBanca.From(DoEdital.FaseId, banca.Id, DoEdital.EtapaId).Value!;
    }

    internal Task PorAPessoaEmMontagemAsync(VinculosDaBanca banca) => Processo.IncluirEmMontagemAsync(banca, Pessoa, FuncaoNaBanca.Presidencia);

    internal Task DesignarAPessoaAsync(VinculosDaBanca banca) => Processo.DesignarAsync(banca, Pessoa, FuncaoNaBanca.Presidencia);

    /// <summary>Põe a pessoa como suplente da banca, no lugar de quem a preside durante todo o dia de trabalho.</summary>
    internal async Task PorAPessoaComoSubstitutaAsync(VinculosDaBanca banca)
    {
        PessoaDaBanca quemPreside = new("emissor", "preside-uma");
        DesignacaoNaBanca substituida = await Processo.DesignarAsync(banca, quemPreside, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca substituta = await Processo.DesignarAsync(banca, Pessoa, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        Processo.Contexto.Add(SubstituicaoNaBanca.Criar(banca.BancaId, substituida.Id, substituta.Id, PeriodoDaSubstituicao.Criar(Dia, Dia.AddDays(1)),
            CenarioDeDesignacaoParaAutorizacao.Presidente, TextoSensivelCifrado.Reidratar([1, 2, 3]), CenarioDeDesignacaoParaAutorizacao.Inicio));
        await Processo.Contexto.SaveChangesAsync();
    }

    /// <summary>Encerra a banca sem revogar as designações dela.</summary>
    internal async Task EncerrarBancaAsync(VinculosDaBanca banca)
    {
        CadastroDaBanca cadastro = await Processo.Contexto.Set<CadastroDaBanca>().SingleAsync(item => item.Id == banca.BancaId);
        cadastro.Encerrar(CenarioDeDesignacaoParaAutorizacao.Presidente, CenarioDeDesignacaoParaAutorizacao.Inicio).IsSuccess.Should().BeTrue();
        await Processo.Contexto.SaveChangesAsync();
    }

    /// <summary>Confirma a composição da banca e, se for aceita, a transação.</summary>
    internal async Task<IReadOnlyList<string>> ConfirmarAsync(TransacaoQueRetemBloqueios transacao, VinculosDaBanca banca, IVerificadorDeAcesso? acesso = null) =>
        await EncerrarAsync(transacao, await ApoioDoBloqueioDaBanca.ConfirmarAsync(
            transacao, Processo, banca, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1), acesso));

    /// <summary>Muda os períodos da banca e, se for aceito, confirma a transação.</summary>
    internal async Task<IReadOnlyList<string>> MudarPeriodosAsync(
        TransacaoQueRetemBloqueios transacao, VinculosDaBanca banca, IVerificadorDeAcesso acesso, params PeriodoDeTrabalhoInformado[] periodos)
    {
        CadastroDaBancaRepository cadastros = new(transacao.Contexto);
        PrecondicaoIfMatch lida = PrecondicaoIfMatch.DeTags(
            [(await cadastros.ListarParaLeituraAsync(Processo.ProcessoId, [banca.BancaId], default))[banca.BancaId].Revisao.ETag]);
        Result<RevisaoDoRegistro> alterado = await MontarAlteracao(transacao, banca, acesso)
            .Handle(new(new(Processo.ProcessoId, banca.FaseId, banca.EtapaId, banca.BancaId), Dados(periodos), lida), default);
        return await EncerrarAsync(transacao, alterado.IsSuccess ? Result.Success() : Result.ValidationFailure(alterado.Errors));
    }

    private static AlterarCadastroDaBancaCommandHandler MontarAlteracao(TransacaoQueRetemBloqueios transacao, VinculosDaBanca banca, IVerificadorDeAcesso acesso)
    {
        (_, IUnidadeDasBancasNaVersaoVigente fases, IUserContext usuario, IUnitOfWork unidade) = Colaboradores(transacao, banca);
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(transacao.Contexto);
        CadastroDaBancaRepository cadastros = new(transacao.Contexto);
        AnalisesNaVersaoVigente analises = new(new ConfiguracaoVigenteDoProcesso(processos, ExemploDeProcessoSeletivo.Registro), TimeProvider.System);
        return new(new AcessoAoCadastroDasBancas(acesso, fases, processos, analises), new CadastroDaBancaSobTrava(Repositorio(transacao, EsperaMaxima), cadastros),
            cadastros, MontarLeituraDaDesignacao(transacao), new ResolvedorFusoDeTeste(), new AutoriaDoAto(usuario, TimeProvider.System),
            unidade);
    }

    private static async Task<IReadOnlyList<string>> EncerrarAsync(TransacaoQueRetemBloqueios transacao, Result resultado)
    {
        if (resultado.IsSuccess)
        {
            await transacao.ConfirmarAsync();
        }

        return [.. resultado.Errors.Select(static erro => erro.Error.Code)];
    }

    private Task<IdentidadeDaBanca> IdentidadeDaBancaDoEditalAsync() =>
        Processo.Contexto.Set<IdentidadeDaBanca>().AsNoTracking().SingleAsync(banca => banca.Id == DoEdital.BancaId);

    // A fase do processo de teste não é organizada em chamadas, e o período não diz a chamada.
    private static DadosDoCadastroDaBanca Dados(PeriodoDeTrabalhoInformado[] periodos) =>
        new("Banca de entrevista", null, periodos) { FaseOrganizadaEmChamadas = false };

    public ValueTask DisposeAsync() => Processo.DisposeAsync();
}
