namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DecisoesDaPessoaNasBancasTests
{
    private static readonly DateTimeOffset Instante = RecursoContraAClassificacaoDoPsr.PublicadoEm;

    private readonly IEncaminhamentosDaConvocacaoRepository _encaminhamentos = Substitute.For<IEncaminhamentosDaConvocacaoRepository>();
    private readonly IResultadosDasAvaliacoesRepository _resultados = Substitute.For<IResultadosDasAvaliacoesRepository>();
    private readonly IAvaliacoesDaConvocacaoRepository _avaliacoes = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    private readonly ICifradorDoParecer _cifrador = Substitute.For<ICifradorDoParecer>();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly Guid _chamadaId = Guid.CreateVersion7();

    [Fact]
    public async Task Obter_ComFaltaPublicada_ParticipouComDecisaoDesfavoravelSemLerParecer()
    {
        EditalComAnaliseDocumentalDeTeste edital = new();
        Inscricao inscricao = Inscricao(edital);
        ForamEncaminhadas(edital, inscricao, edital.Bancas[0]);
        _resultados.ListarDoAtoAsync(default, default, default!, default).ReturnsForAnyArgs(
            [new ResultadoPublicadoDaAvaliacao(Guid.NewGuid(), inscricao.Id, OrigemDoResultadoDaAvaliacao.Falta, null,
                new(Guid.NewGuid(), edital.Bancas[0], Guid.NewGuid()))]);

        ParticipacaoNoResultado participacao = await ObterAsync(edital, inscricao);

        participacao.Conhecida.Should().BeTrue();
        participacao.Decisoes.Should().ContainSingle().Which.Desfavoravel.Should().BeTrue();
        await _avaliacoes.DidNotReceiveWithAnyArgs().ListarPareceresAsync(default!, default);
        await _cifrador.DidNotReceiveWithAnyArgs().DecifrarParecerAsync(default, default!, default);
    }

    [Theory(DisplayName = "Com parecer publicado, a decisão da análise documental é desfavorável quando ele não defere")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Obter_ComParecerPublicado_DizSeFoiDesfavoravel(bool deferido)
    {
        EditalComAnaliseDocumentalDeTeste edital = new();
        Inscricao inscricao = Inscricao(edital);
        ForamEncaminhadas(edital, inscricao, edital.Bancas[0]);
        TemLinha(inscricao, edital.Bancas[0], Parecer(deferido));

        ParticipacaoNoResultado participacao = await ObterAsync(edital, inscricao);

        DecisaoDaPessoa decisao = participacao.Decisoes.Should().ContainSingle().Which;
        (decisao.Desfavoravel, decisao.Decisao.Lugar, decisao.Decisao.ChamadaId).Should().Be((!deferido, edital.Lugar, _chamadaId));
    }

    [Fact(DisplayName = "Quem foi à banca e ainda não tem linha no ato tem participação desconhecida")]
    public async Task Obter_EncaminhadaSemLinha_Desconhecida()
    {
        EditalComAnaliseDocumentalDeTeste edital = new();
        Inscricao inscricao = Inscricao(edital);
        ForamEncaminhadas(edital, inscricao, edital.Bancas[0]);

        (await ObterAsync(edital, inscricao)).Should().Be(ParticipacaoNoResultado.Desconhecida);
    }

    [Theory(DisplayName = "Sem banca e sem linha, o convocado pode ser quem não enviou; quem não foi convocado não participou")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Obter_SemBancaESemLinha_DependeDaConvocacao(bool convocada)
    {
        EditalComAnaliseDocumentalDeTeste edital = new();
        Inscricao inscricao = Inscricao(edital);
        _convocacoes.DaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>())
            .Returns(convocada ? [Convocacao(edital, inscricao)] : []);

        (await ObterAsync(edital, inscricao)).Should().Be(
            convocada ? ParticipacaoNoResultado.Desconhecida : ParticipacaoNoResultado.NaoParticipou);
    }

    [Fact(DisplayName = "Quem foi a duas bancas do mesmo tipo no mesmo lugar tem participação desconhecida")]
    public async Task Obter_EmDuasBancasDoMesmoTipo_Desconhecida()
    {
        EditalComAnaliseDocumentalDeTeste edital = new(bancasDaAnalise: 2);
        Inscricao inscricao = Inscricao(edital);
        ForamEncaminhadas(edital, inscricao, [.. edital.Bancas]);

        (await ObterAsync(edital, inscricao)).Should().Be(ParticipacaoNoResultado.Desconhecida);
    }

    [Fact(DisplayName = "O ato publicado por uma banca que não avalia o tipo não traz decisão dele")]
    public async Task Obter_AtoDeOutraBanca_NaoParticipou()
    {
        EditalComAnaliseDocumentalDeTeste edital = new();

        (await ObterAsync(edital, Inscricao(edital), bancaDoAto: Guid.CreateVersion7()))
            .Should().Be(ParticipacaoNoResultado.NaoParticipou);
    }

    [Fact(DisplayName = "Ato que não é de uma chamada tem participação desconhecida")]
    public async Task Obter_AtoSemChamada_Desconhecida()
    {
        EditalComAnaliseDocumentalDeTeste edital = new();

        (await ObterAsync(edital, Inscricao(edital), deChamada: false)).Should().Be(ParticipacaoNoResultado.Desconhecida);
    }

    [Fact(DisplayName = "Quem não concluiu o envio pode contestar a análise documental, como resultado desfavorável")]
    public async Task Obter_SemEnvio_AnaliseDocumentalDesfavoravel()
    {
        EditalComAnaliseDocumentalDeTeste edital = new();
        Inscricao inscricao = Inscricao(edital);
        TemLinhaSemEnvio(inscricao);

        ParticipacaoNoResultado participacao = await ObterAsync(edital, inscricao);

        DecisaoDaPessoa decisao = participacao.Decisoes.Should().ContainSingle().Which;
        (decisao.Desfavoravel, decisao.Decisao.Lugar, decisao.Decisao.ChamadaId).Should().Be((true, edital.Lugar, _chamadaId));
        Enum.GetValues<QuemPodeRecorrer>().Should().OnlyContain(quemPode => DireitoDeRecorrer.Conferir(quemPode, participacao).IsSuccess);
    }

    [Fact(DisplayName = "No resultado publicado por uma banca, quem foi a outra do mesmo tipo não participou")]
    public async Task Obter_AtoPorBancaEPessoaEmOutraDoMesmoTipo_NaoParticipou()
    {
        EditalComAnaliseDocumentalDeTeste edital = new(bancasDaAnalise: 2);
        Inscricao inscricao = Inscricao(edital);
        ForamEncaminhadas(edital, inscricao, edital.Bancas[1]);

        (await ObterAsync(edital, inscricao, bancaDoAto: edital.Bancas[0])).Should().Be(ParticipacaoNoResultado.NaoParticipou);
    }

    [Fact(DisplayName = "Quem não concluiu o envio não participou das outras bancas")]
    public async Task Obter_SemEnvio_NaoParticipouDasOutras()
    {
        EditalComAnaliseDocumentalDeTeste edital = new(comHeteroidentificacao: true);
        Inscricao inscricao = Inscricao(edital);
        TemLinhaSemEnvio(inscricao);
        DecisoesDaPessoaNaHeteroidentificacao decisoes = new(Leitura());

        ParticipacaoNoResultado participacao = await decisoes.ObterAsync(
            Resultado(edital, new(_chamadaId, edital.Versao.Id, null)), inscricao, CancellationToken.None);

        participacao.Should().Be(ParticipacaoNoResultado.NaoParticipou);
    }

    private static Inscricao Inscricao(EditalComAnaliseDocumentalDeTeste edital) =>
        ApoioDaListaDeInscricoes.Enviada(PersonasDeTeste.FernandaDrumond, edital.ProcessoId);

    private ConvocacaoView Convocacao(EditalComAnaliseDocumentalDeTeste edital, Inscricao inscricao) => new(
        Guid.CreateVersion7(), _chamadaId, inscricao.Id, 1, edital.ProcessoId, "habilitacao", edital.Versao.Id,
        new(Instante, Instante.AddDays(2)), new(Guid.CreateVersion7(), "AC", "Ampla concorrência"));

    private void ForamEncaminhadas(EditalComAnaliseDocumentalDeTeste edital, Inscricao inscricao, params Guid[] bancas)
    {
        ChamadaDosConvocados chamada = new(_chamadaId, NumeroDaChamada.Criar(1).Value!, edital.ProcessoId, edital.Versao.Id);
        ConvocacaoDaChamada convocacao = new(Guid.CreateVersion7(), inscricao.Id, "AC");
        _encaminhamentos.ListarDaInscricaoNaChamadaAsync(inscricao.Id, _chamadaId, Arg.Any<CancellationToken>())
            .Returns([.. bancas.Select(banca => EncaminhamentoDaConvocacao.Criar(chamada, convocacao, banca, banca, Instante))]);
    }

    private void TemLinha(Inscricao inscricao, Guid banca, Guid parecerId) =>
        _resultados.ListarDoAtoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new ResultadoPublicadoDaAvaliacao(
                Guid.CreateVersion7(), inscricao.Id, OrigemDoResultadoDaAvaliacao.Parecer, new(Guid.CreateVersion7(), banca, parecerId))]);

    private void TemLinhaSemEnvio(Inscricao inscricao) =>
        _resultados.ListarDoAtoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new ResultadoPublicadoDaAvaliacao(Guid.CreateVersion7(), inscricao.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, null)]);

    private LeituraDaPessoaNasBancas Leitura() => new(_encaminhamentos, _resultados, _avaliacoes, _cifrador, _convocacoes);

    private Guid Parecer(bool deferido)
    {
        CenarioDaConsultaDosCadastros cadastros = new(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);
        ParecerDaBanca parecer = ParecerVigenteNoCadastroAbertoTests.Registrar(
            cadastros, ParecerVigenteNoCadastroAbertoTests.Receber(cadastros).Avaliacao);
        _avaliacoes.ListarPareceresAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([parecer]);
        _cifrador.DecifrarParecerAsync(parecer.Id, parecer.Conteudo, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDoParecer(parecer.Id, deferido, null, null));

        return parecer.Id;
    }

    private Task<ParticipacaoNoResultado> ObterAsync(
        EditalComAnaliseDocumentalDeTeste edital, Inscricao inscricao, bool deChamada = true, Guid? bancaDoAto = null)
    {
        DecisoesDaPessoaNaAnaliseDocumental decisoes = new(Leitura());
        ContextoDaPublicacao? contexto = deChamada ? new(_chamadaId, edital.Versao.Id, bancaDoAto) : null;

        return decisoes.ObterAsync(Resultado(edital, contexto), inscricao, CancellationToken.None);
    }

    private static ResultadoRecorrivel Resultado(EditalComAnaliseDocumentalDeTeste edital, ContextoDaPublicacao? contexto)
    {
        ConfiguracaoPublicada publicada = edital.Envelope.Configuracao;
        AtoDoProcesso ato = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(edital.Versao, Guid.CreateVersion7(), contexto);

        return new(RecursoContraAClassificacaoDoPsr.Prazo(ato, edital.Versao), ato, edital.Versao, edital.Envelope, edital.Recurso,
            publicada.Coleta.Formularios[0]);
    }
}
