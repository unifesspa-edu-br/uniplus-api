namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um recurso contra a classificação, encaminhado à banca de três integrantes do edital publicado em produção, com quórum de dois
/// votos. O prazo de recurso terminou no dia 1, o relógio está no dia 2 e quem atua é a presidência, com acesso permitido.
/// </summary>
internal sealed class CenarioDaBancaQueJulga
{
    internal static readonly Guid BancaId = Guid.CreateVersion7();
    internal static readonly DateTimeOffset FimDoPrazo = BancaDeTeste.Dia(1);

    private readonly Dictionary<Guid, PrazoDaDecisaoRecorrida> _prazoDasDecisoes = [];

    internal CenarioDaBancaQueJulga(byte[]? edital = null, IRegistroCodecsEnvelope? leituraDoEdital = null)
    {
        Presidencia = Banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Banca.Titular("integrante");
        VersaoRegente = RecursoContraAClassificacaoDoPsr.Edital(Julgamento.ProcessoSeletivoId, edital ?? EditalComABanca());
        Ato = new(VersaoRegente.Id, new UnidadeDaFase(Guid.CreateVersion7(), Guid.CreateVersion7()), Guid.CreateVersion7(),
            VinculosDaBanca.From(Guid.CreateVersion7(), BancaId, null, VersaoRegente.Id).Value!);
        Receber(FimDoPrazo);
        Julgamento.Encaminhar(BancaId, VersaoRegente.Id, null, BancaDeTeste.Dia(0));
        Montagem = new(new ConfiguracaoVigenteDoProcesso(Processos, leituraDoEdital ?? new EnvelopeCodec()), Prazos, Composicoes, Usuario);
        ResponderAsLeituras();
        Atua(Presidencia);
        Permitir(ResultadoDoAcesso.Permitido);
    }

    internal BancaDeTeste Banca { get; } = new();
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal VersaoConfiguracao VersaoRegente { get; }
    internal AtoAutorizadoDaBanca Ato { get; }
    internal MontagemDaAtuacaoNoJulgamento Montagem { get; }
    internal FakeTimeProvider Relogio { get; } = new(BancaDeTeste.Dia(2));
    internal JulgamentoDeRecurso Julgamento { get; } = JulgamentoDeRecurso.Abrir(
        Guid.CreateVersion7(), Guid.CreateVersion7(), RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao, BancaDeTeste.Dia(0));

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal IJulgamentosDeRecurso Julgamentos { get; } = Substitute.For<IJulgamentosDeRecurso>();
    internal IPrazoDeRecursoRepository Prazos { get; } = Substitute.For<IPrazoDeRecursoRepository>();
    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    internal IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();
    internal IUserContext Usuario { get; } = Substitute.For<IUserContext>();

    internal static byte[] EditalComABanca() =>
        RecursoContraAClassificacaoDoPsr.ComBancasDeRecurso(CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr), BancaId);

    /// <summary>Reúne ao julgamento um recurso cujo prazo termina no instante informado.</summary>
    internal void Receber(DateTimeOffset fimDoPrazo)
    {
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(Julgamento);
        _prazoDasDecisoes[recorrida.Id] = new(fimDoPrazo, VersaoRegente.Id);
        Julgamento.Receber(recorrida);
    }

    internal PropostaDoJulgamento Propor() =>
        Julgamento.Propor(itemMelhora: true, new AutoriaDoRegistro("conta-de-teste", "Pessoa de Teste", BancaDeTeste.Dia(2))).ValorEsperado();

    /// <summary>A pessoa que faz os próximos pedidos.</summary>
    internal void Atua(DesignacaoNaBanca quem)
    {
        Usuario.Issuer.Returns(quem.Pessoa.Emissor);
        Usuario.UserId.Returns(quem.Pessoa.ContaId);
    }

    internal void Permitir(ResultadoDoAcesso resultado)
    {
        Acesso.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(pedido => DecisaoDeAcessoDeTeste.Tomada(resultado, pedido.Arg<PermissionRequirement>(), pedido.Arg<ResourceContext?>()));
        Acesso.PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(resultado);
    }

    internal Task<Result<JulgamentoDeRecursoParaABancaDto>> ConsultarAsync(Guid? julgamentoId = null) =>
        ObterJulgamentoDeRecursoDaBancaQueryHandler.Handle(new(Julgamento.ProcessoSeletivoId, Ato, julgamentoId ?? Julgamento.Id),
            Julgamentos, Montagem, Motivos, Acesso, Relogio, CancellationToken.None);

    internal Task<Result<ReciboDoVotoDto>> VotarAsync(string? sentido, Guid? propostaId = null, Guid? julgamentoId = null) =>
        VotarNoJulgamentoCommandHandler.Handle(
            new(Alvo(julgamentoId), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(), sentido),
            SobTrava(), Gravacao(), CancellationToken.None);

    internal async Task VotarAsync(DesignacaoNaBanca quem, string sentido)
    {
        Atua(quem);
        (await VotarAsync(sentido).ConfigureAwait(false)).ValorEsperado();
    }

    internal Task<Result<ReciboDoEncerramentoDaVotacaoDto>> EncerrarAsync(Guid? propostaId = null) =>
        EncerrarVotacaoDoJulgamentoCommandHandler.Handle(
            new(Alvo(julgamentoId: null), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7()), SobTrava(), Gravacao(), CancellationToken.None);

    private AlvoDoAtoNoJulgamento Alvo(Guid? julgamentoId) => new(Julgamento.ProcessoSeletivoId, Ato, julgamentoId ?? Julgamento.Id);

    private JulgamentoSobTrava SobTrava() => new(Processos, Composicoes, Acesso, Julgamentos, Montagem, Relogio);

    private GravacaoDoJulgamento Gravacao() => new(Julgamentos, UnidadeDeTrabalho);

    private void ResponderAsLeituras()
    {
        Guid processoId = Julgamento.ProcessoSeletivoId;
        Processos.ObterVersaoVigenteAsync(processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(VersaoRegente);
        Processos.ObterVersaoDoProcessoAsync(processoId, VersaoRegente.Id, Arg.Any<CancellationToken>()).Returns(VersaoRegente);
        Julgamentos.ObterAsync(processoId, BancaId, Julgamento.Id, Arg.Any<CancellationToken>()).Returns(Julgamento);
        Prazos.ObterPrazosDasDecisoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_prazoDasDecisoes);
        Composicoes.ObterDaBancaAsync(BancaId, Arg.Any<CancellationToken>()).Returns(_ => Banca.Composicao);
        Motivos.ListarDaVersaoPublicadaAsync(processoId, VersaoRegente.NumeroVersao, Arg.Any<CancellationToken>()).Returns([]);
    }
}
