namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AssuncaoNaTransacaoDeTeste;

using InicioDaAnaliseDaConvocacao = Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros.InicioDaAnaliseDaConvocacao;

/// <summary>
/// Os comandos da agenda com os repositórios reais, dentro de uma transação que o teste confirma quando quer. A leitura do Ingresso é
/// substituída: o envio de toda convocação terminou anteontem.
/// </summary>
internal sealed class ComandosDaAgendaNaTransacao
{
    internal static readonly PessoaDaBanca Autora = new("emissor", "quem-agenda");
    private readonly AgendaDasBancasNoBancoDeTeste _cenario;
    private readonly ProcessoSeletivoRepository _processos;
    private readonly ConfiguracaoVigenteDoProcesso _configuracoes;
    private readonly AgendaDasBancasRepository _agenda;
    private readonly AcessoAAgendaSobTrava _acesso;
    private readonly PermissaoSelecao _permissao;
    private readonly TravasDaAgenda _travas;
    private readonly GravacaoDaAgenda _gravacao;
    private readonly LeituraDasRegrasDaChamada _chamadas;
    private readonly LocalDaSessaoPresencial _locais;
    private readonly UniPlusDbContext _contexto;
    private bool _podeAgendar = true;

    /// <param name="transacao">A transação dos comandos.</param>
    /// <param name="cenario">A banca e a chamada das sessões.</param>
    /// <param name="quemConduz">Quem entrou pela condução da banca, que o banco confere de novo; nulo para quem entrou pela unidade.</param>
    /// <param name="quemConsulta">Quem agenda pela unidade e também está designado à banca.</param>
    internal ComandosDaAgendaNaTransacao(TransacaoQueRetemBloqueios transacao, AgendaDasBancasNoBancoDeTeste cenario,
        PessoaDaBanca? quemConduz = null, PessoaDaBanca? quemConsulta = null)
    {
        (_cenario, _contexto) = (cenario, transacao.Contexto);
        _processos = ProcessoSeletivoRepositoryDeTeste.Criar(transacao.Contexto, Espera);
        _configuracoes = new(_processos, ExemploDeProcessoSeletivo.Registro);
        _agenda = Repositorio(transacao.Contexto);
        _permissao = quemConduz is null ? PermissaoSelecao.SessoesDaBancaAgendar : PermissaoSelecao.SessoesDaBancaConduzir;
        IVerificadorDeAcesso verificador = AtribuicaoNaTransacaoDeTeste.Verificador(
            new(transacao.Contexto, new LugarDaBancaNaVersao(_configuracoes)), quemConduz ?? quemConsulta ?? Autora);
        verificador.AvaliarAsync(PermissaoSelecao.SessoesDaBancaAgendar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(_podeAgendar ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado,
                chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()!));
        _acesso = new(verificador, _processos, new CadastroDaBancaRepository(transacao.Contexto));
        _travas = new(_processos, ApoioDoBloqueioDaBanca.Repositorio(transacao, ApoioDoBloqueioDaBanca.EsperaMaxima), _agenda,
            new AvaliacoesDaConvocacaoRepository(transacao.Contexto, Espera));
        (_, _, _, IUnitOfWork unidade) = ApoioDoBloqueioDaBanca.Colaboradores(transacao, cenario.Vinculos);
        _gravacao = new(unidade);
        _chamadas = new(_agenda, _configuracoes, new InicioDaAnaliseDaConvocacao(
            Chamadas(cenario, _agenda), _processos, ExemploDeProcessoSeletivo.Registro, CenarioDeInscricaoPublicada.Fuso()),
            new ComposicaoDaBancaRepository(transacao.Contexto, Espera));
        _locais = new(new CadastroDaBancaRepository(transacao.Contexto), _configuracoes);
    }

    /// <summary>O motivo da remarcação que agendar, alterar e incluir levam; nulo, os pedidos vão sem motivo.</summary>
    internal string? MotivoDaRemarcacao { get; init; }

    private static AutoriaDoAto Autoria => new(Usuario(Autora), TimeProvider.System);

    private static PreparoDoMotivoDaRemarcacao Preparo => new(new CifradorDeTextoSensivel(ApoioDoBloqueioDaBanca.Cifra()));

    internal void RetirarPermissaoDeAgendar() => _podeAgendar = false;

    internal static AgendaDasBancasRepository Repositorio(UniPlusDbContext contexto) => new(contexto, Espera, ProtecaoDaAgendaDeTeste.Cifra, ProtecaoDaAgendaDeTeste.Indice);

    internal async Task<Result<SessaoDaBancaGravadaDto>> AgendarAsync(DadosDaSessaoNoPedido dados, params ParticipantePedido[] pessoas) =>
        (await AgendarSessaoDaBancaCommandHandler.Handle(
            new(_cenario.Banca.ProcessoSeletivoId, await AcessoAsync(), _cenario.Banca.ChamadaId, dados, pessoas, MotivoDaRemarcacao),
            Preparo, _travas, new(_acesso, _agenda, _chamadas, _locais, _gravacao), Autoria, CancellationToken.None)).Resposta;

    internal async Task<Result<SessaoDaBancaGravadaDto>> AlterarAsync(Guid sessaoId, int versao, DadosDaSessaoNoPedido dados) =>
        (await AlterarSessaoDaBancaCommandHandler.Handle(new(await AlvoAsync(sessaoId, versao), dados, MotivoDaRemarcacao), Preparo, _travas,
            new(new(_acesso, _agenda), _chamadas, _locais, _agenda, _gravacao), Autoria, CancellationToken.None)).Resposta;

    internal async Task<Result<SessaoDaBancaGravadaDto>> IncluirAsync(Guid sessaoId, int versao, params ParticipantePedido[] pessoas) =>
        (await IncluirParticipantesNaSessaoCommandHandler.Handle(new(await AlvoAsync(sessaoId, versao), pessoas, MotivoDaRemarcacao), Preparo,
            _travas, new(new(_acesso, _agenda), _chamadas, _agenda, _gravacao), Autoria, CancellationToken.None)).Resposta;

    /// <summary>Registra a presença por quem conduz a banca, que o banco confere de novo.</summary>
    internal async Task<Result<SessaoDaBancaGravadaDto>> RegistrarPresencasAsync(
        Guid sessaoId, int versao, string? justificativa, params PresencaInformada[] registros) =>
        await RegistrarPresencasCommandHandler.Handle(
            new(await AlvoAsync(sessaoId, versao, PermissaoSelecao.SessoesDaBancaRegistrarPresenca), registros, justificativa),
            new(new CifradorDeTextoSensivel(ApoioDoBloqueioDaBanca.Cifra())), _travas, MontarRegistro(), Autoria, CancellationToken.None);

    private RegistroDasPresencas MontarRegistro()
    {
        LeituraDosCiclosDosItens ciclos = new(new AtoDoProcessoRepository(_contexto),
            new DeclaracoesDeCicloNovoDasVersoes(_processos, ExemploDeProcessoSeletivo.Registro));
        LeituraParaRegistrarPresencas leitura = new(new(_configuracoes, new(ciclos)),
            new(_configuracoes, new MotivoDeDecisaoDoProcessoRepository(_contexto)), _agenda, _chamadas,
            new(_processos, ExemploDeProcessoSeletivo.Registro, new ParametrosDaEntrevistaRepository(_contexto)));
        return new(new(_acesso, _agenda), leitura, _agenda, _gravacao);
    }

    private async Task<SessaoAAlterar> AlvoAsync(Guid sessaoId, int versao, PermissaoSelecao? permissao = null) =>
        new(_cenario.Banca.ProcessoSeletivoId, await AcessoAsync(permissao), sessaoId, PrecondicaoIfMatch.DeTags([$"\"{versao}\""]));

    private async Task<AcessoAAgendaDasBancas> AcessoAsync(PermissaoSelecao? permissao = null)
    {
        AtoAutorizadoDaBanca ato = await AtoAsync();
        return new AcessoAAgendaDasBancas(ato, Permitida(ato, permissao ?? _permissao));
    }

    private DecisaoPermitida Permitida(AtoAutorizadoDaBanca ato, PermissaoSelecao permissao) => DecisaoDeAcessoDeTeste.Permitida(
        permissao.Requisito, ato.Recurso(_cenario.Banca.ProcessoSeletivoId, permissao.Requisito.Sensibilidade).Value!);

    private async Task<AtoAutorizadoDaBanca> AtoAsync()
    {
        Result<ConfiguracaoVigente> vigente = await _configuracoes.LerAsync(_cenario.Banca.ProcessoSeletivoId, DateTimeOffset.UtcNow, CancellationToken.None);
        VinculosDaBanca vinculos = _cenario.Vinculos;
        return AtoAutorizadoDaBanca.DaAgendaDasBancas(vigente.Value!, vinculos.FaseId, vinculos.EtapaId!.Value, vinculos.BancaId)
            ?? throw new InvalidOperationException("A banca do cenário não marca sessões.");
    }

    private static IChamadasPublicadasReader Chamadas(AgendaDasBancasNoBancoDeTeste cenario, AgendaDasBancasRepository agenda)
    {
        IChamadasPublicadasReader chamadas = Substitute.For<IChamadasPublicadasReader>();
        chamadas.DoProcessoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            ChamadaNaBanca chamada = (await agenda.ObterChamadaAsync(cenario.Banca, CancellationToken.None))!;
            string fase = await EnvioTerminadoAnteontem.ChaveDaFaseAsync(cenario.Contexto, cenario.Banca.ProcessoSeletivoId, CancellationToken.None);
            DateTimeOffset fim = EnvioTerminadoAnteontem.Fim;
            return (IReadOnlyList<ChamadaPublicadaView>)[new(
                cenario.Banca.ChamadaId, 2, fase, chamada.VersaoConfiguracaoId, fim.AddDays(-5), fim.AddDays(-5), fim, Excluida: false)];
        });
        return chamadas;
    }
}
