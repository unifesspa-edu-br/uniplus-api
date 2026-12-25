namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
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
/// a mesma pessoa preside todas. Se pedido, o edital declara na etapa uma segunda banca de entrevista, com outro papel.
/// </summary>
internal sealed class CenarioDeBancasDaMesmaAnalise : IAsyncDisposable
{
    private const string ChaveDaQueImporta = "banca_entrevista_que_importa";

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

    /// <summary>
    /// Com outra banca de entrevista declarada na mesma etapa, cujo papel é importar candidatos: as duas são paralelas e fazem análises
    /// diferentes.
    /// </summary>
    internal static async Task<CenarioDeBancasDaMesmaAnalise> CriarComDuasEntrevistasAsync(ProcessoSeletivoDbFixture fixture)
    {
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            fixture.CreateDbContext, declararNoProcesso: AcrescentarEntrevistaQueImporta);
        return new(processo, await BancaPelaChaveAsync(processo, "banca_etapa"));
    }

    internal Task<VinculosDaBanca> EntrevistaQueImportaAsync() => BancaPelaChaveAsync(Processo, ChaveDaQueImporta);

    internal static PeriodoDeTrabalhoInformado Horas(int inicio, int fim) => new(null, Dia.AddHours(inicio), Dia.AddHours(fim));

    /// <summary>Dá os períodos à banca do edital.</summary>
    internal Task DarHorarioABancaDoEditalAsync(params PeriodoDeTrabalhoInformado[] periodos) => DarHorarioAsync(DoEdital, periodos);

    /// <summary>Dá os períodos a uma banca que o edital declara.</summary>
    internal async Task DarHorarioAsync(VinculosDaBanca banca, params PeriodoDeTrabalhoInformado[] periodos)
    {
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(await IdentidadeAsync(banca));
        cadastro.Alterar(Dados(periodos), CenarioDeDesignacaoParaAutorizacao.Presidente, CenarioDeDesignacaoParaAutorizacao.Inicio).IsSuccess.Should().BeTrue();
        Processo.Contexto.Add(cadastro);
        await Processo.Contexto.SaveChangesAsync();
    }

    /// <summary>Cadastra uma banca ao lado da do edital, com os períodos dados.</summary>
    internal async Task<VinculosDaBanca> CadastrarAsync(params PeriodoDeTrabalhoInformado[] periodos)
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.CadastrarAoLadoDe(await IdentidadeAsync(DoEdital));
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
        TransacaoQueRetemBloqueios transacao, VinculosDaBanca banca, IVerificadorDeAcesso acesso, params PeriodoDeTrabalhoInformado[] periodos) =>
        await EncerrarAsync(transacao, await AlterarPeriodosAsync(transacao, banca, acesso, periodos));

    /// <summary>Muda os períodos da banca sem confirmar a transação, que segue com as bancas bloqueadas.</summary>
    internal async Task<Result> AlterarPeriodosAsync(
        TransacaoQueRetemBloqueios transacao, VinculosDaBanca banca, IVerificadorDeAcesso acesso, params PeriodoDeTrabalhoInformado[] periodos)
    {
        CadastroDaBancaRepository cadastros = new(transacao.Contexto);
        PrecondicaoIfMatch lida = PrecondicaoIfMatch.DeTags(
            [(await cadastros.ListarParaLeituraAsync(Processo.ProcessoId, [banca.BancaId], default))[banca.BancaId].Revisao.ETag]);
        Result<RevisaoDoRegistro> alterado = await MontarAlteracao(transacao, banca, acesso)
            .Handle(new(new(Processo.ProcessoId, banca.FaseId, banca.EtapaId, banca.BancaId), Dados(periodos), lida), default);
        return alterado.IsSuccess ? Result.Success() : Result.ValidationFailure(alterado.Errors);
    }

    /// <summary>A primeira banca de cada análise da fase, como a consulta da unidade as lista.</summary>
    internal async Task<IReadOnlyList<Guid>> BancasQueIdentificamAsAnalisesAsync()
    {
        Result<AnalisesComBancasDto> lista = await MontarConsultaDasAnalises(Processo.Contexto)
            .Handle(new(Processo.ProcessoId, DoEdital.FaseId), default);
        return [.. lista.Value!.Analises.Select(static analise => analise.BancaDeclaradaId)];
    }

    private static ListarAnalisesComBancasQueryHandler MontarConsultaDasAnalises(UniPlusDbContext contexto)
    {
        IVerificadorDeAcesso acesso = AcessoQueAvaliaPermitindo();
        IOptions<TravaDoProcessoOptions> opcoes = Options.Create(new TravaDoProcessoOptions());
        CadastroDaBancaRepository cadastros = new(contexto);
        AnalisesNaVersaoVigente analises = new(
            new ConfiguracaoVigenteDoProcesso(ProcessoSeletivoRepositoryDeTeste.Criar(contexto), ExemploDeProcessoSeletivo.Registro), TimeProvider.System);
        return new(new AcessoAsAnalisesDaFase(analises), acesso, new FormaDeEncaminhamentoRepository(contexto, opcoes),
            new SituacaoAtualDasBancas(new ComposicaoDaBancaRepository(contexto, opcoes), new DesignacoesDeQuemAvaliaRepository(contexto, opcoes), cadastros),
            new LeituraDoCadastroDasBancas(cadastros, new ParametrosDaEntrevistaRepository(contexto),
                new EscolhaDaListaDeConferenciaRepository(contexto)), TimeProvider.System);
    }

    private static IVerificadorDeAcesso AcessoQueAvaliaPermitindo()
    {
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => DecisaoDeAcessoDeTeste.Tomada(
            ResultadoDoAcesso.Permitido, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext>()));
        return acesso;
    }

    private static AlterarCadastroDaBancaCommandHandler MontarAlteracao(TransacaoQueRetemBloqueios transacao, VinculosDaBanca banca, IVerificadorDeAcesso acesso)
    {
        (_, IUnidadeDasBancasNaVersaoVigente fases, IUserContext usuario, IUnitOfWork unidade) = Colaboradores(transacao, banca);
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(transacao.Contexto);
        CadastroDaBancaRepository cadastros = new(transacao.Contexto);
        AnalisesNaVersaoVigente analises = new(new ConfiguracaoVigenteDoProcesso(processos, ExemploDeProcessoSeletivo.Registro), TimeProvider.System);
        ComposicaoDaBancaRepository composicoes = Repositorio(transacao, EsperaMaxima);
        LeituraDaDesignacao leitura = MontarLeituraDaDesignacao(transacao);
        CadastroDaBancaSobTrava sobTrava = new(new BloqueioDasBancasParalelas(leitura, composicoes), composicoes, cadastros);
        return new(new AcessoAoCadastroDasBancas(acesso, fases, processos, analises), sobTrava, cadastros, leitura,
            new ResolvedorFusoDeTeste(), new AutoriaDoAto(usuario, TimeProvider.System), unidade);
    }

    private static async Task<IReadOnlyList<string>> EncerrarAsync(TransacaoQueRetemBloqueios transacao, Result resultado)
    {
        if (resultado.IsSuccess)
        {
            await transacao.ConfirmarAsync();
        }

        return [.. resultado.Errors.Select(static erro => erro.Error.Code)];
    }

    private static void AcrescentarEntrevistaQueImporta(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        BancaDaEtapa queImporta = BancaDaEtapa.Criar(ChaveLocal.Criar(ChaveDaQueImporta).Value!,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Entrevista, PapelDaBanca.ImportaCandidatos),
            RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
                ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);
        BancaDaEtapa[] bancas = [.. etapa.Bancas, queImporta];
        etapa.DefinirBancas(bancas);
        Result definidas = processo.DefinirEtapas(
            [.. processo.Etapas], CenarioDeDesignacaoParaAutorizacao.ConferenciasComModalidadeAc(bancas.Select(static banca => banca.Chave)));
        definidas.IsSuccess.Should().BeTrue(definidas.Error?.Message);
    }

    private static async Task<VinculosDaBanca> BancaPelaChaveAsync(CenarioDeDesignacaoParaAutorizacao processo, string chave)
    {
        ProcessoSeletivo carregado = await CenarioIdentidadeDasBancas.CarregarAsync(processo.Contexto, processo.ProcessoId);
        EtapaProcesso etapa = carregado.Etapas.Single();
        BancaDaEtapa banca = etapa.Bancas.Single(item => item.Chave == ChaveLocal.Criar(chave).Value);
        return VinculosDaBanca.From(processo.Banca.FaseId, banca.Id, etapa.Id).Value!;
    }

    private Task<IdentidadeDaBanca> IdentidadeAsync(VinculosDaBanca vinculos) =>
        Processo.Contexto.Set<IdentidadeDaBanca>().AsNoTracking().SingleAsync(banca => banca.Id == vinculos.BancaId);

    // A fase do processo de teste não é organizada em chamadas, e o período não diz a chamada.
    private static DadosDoCadastroDaBanca Dados(PeriodoDeTrabalhoInformado[] periodos) =>
        new("Banca de entrevista", null, periodos) { FaseOrganizadaEmChamadas = false };

    public ValueTask DisposeAsync() => Processo.DisposeAsync();
}
