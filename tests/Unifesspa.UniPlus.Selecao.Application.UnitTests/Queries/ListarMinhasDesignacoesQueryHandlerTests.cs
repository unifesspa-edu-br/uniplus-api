namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListarMinhasDesignacoesQueryHandlerTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly IMinhasDesignacoes _designacoes = Substitute.For<IMinhasDesignacoes>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly ICertameDivulgadoRepository _certames = Substitute.For<ICertameDivulgadoRepository>();
    private readonly ICadastroDaBancaRepository _cadastros = Substitute.For<ICadastroDaBancaRepository>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly Guid _processoId = Guid.NewGuid();

    public ListarMinhasDesignacoesQueryHandlerTests()
    {
        _usuario.Issuer.Returns("emissor");
        _usuario.UserId.Returns("conta");
        _certames.ObterNomesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [_processoId] = "Processo de seleção" });
        _cadastros.ListarParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, CadastroNaRevisao>());
    }

    [Fact]
    public async Task Handle_BancaPublicada_DevolveDadosDaAnalise()
    {
        (Guid bancaId, string tipo, string codigo, string fase, _) = await PrepararBancaPublicadaAsync();
        Result<IReadOnlyList<MinhaDesignacaoDto>> resultado = await ConsultarAsync();
        MinhaDesignacaoDto designacao = resultado.Value.Should().ContainSingle().Subject;
        designacao.Processo.Nome.Should().Be("Processo de seleção");
        designacao.Banca.Should().Be(new BancaDaMinhaDesignacaoDto(bancaId, $"{tipo} — Redação", new(codigo, tipo), fase, "Redação"));
    }

    [Fact]
    public async Task Handle_BancaComNomeCadastrado_DevolveNomeDaUnidade()
    {
        (Guid bancaId, _, _, _, EnvelopeReidratado envelope) = await PrepararBancaPublicadaAsync();
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Declaradas(envelope.Configuracao, _processoId).Single(item => item.Id == bancaId);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Alterar(new("Banca da unidade", null, []), new PessoaDaBanca("emissor", "conta"), Agora).IsSuccess.Should().BeTrue();
        _cadastros.ListarParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, CadastroNaRevisao> { [bancaId] = new(cadastro, new(1)) });
        Result<IReadOnlyList<MinhaDesignacaoDto>> resultado = await ConsultarAsync();
        resultado.Value.Should().ContainSingle().Which.Banca?.Nome.Should().Be("Banca da unidade");
    }

    [Theory]
    [InlineData(true, false, false, false, "REVOGADA")]
    [InlineData(false, true, false, false, "AINDA_NAO_COMECOU")]
    [InlineData(false, false, false, false, "ENCERRADA")]
    [InlineData(false, false, true, true, "SUBSTITUIDA")]
    [InlineData(false, false, true, false, "EM_EXERCICIO")]
    public async Task Handle_CadaSituacao_DevolveCodigoEsperado(bool revogada, bool futura, bool vigente, bool substituida, string esperada)
    {
        MinhaDesignacaoLida linha = Linha(Guid.NewGuid(), futura ? Agora.AddDays(1) : Agora.AddDays(-1), revogada, vigente, substituida);
        Preparar([linha]);
        Result<IReadOnlyList<MinhaDesignacaoDto>> resultado = await ConsultarAsync();
        resultado.Value.Should().ContainSingle().Which.Situacao.Codigo.Should().Be(esperada);
    }

    [Fact]
    public async Task Handle_BancaAusente_DevolveBancaNula()
    {
        Preparar([Linha(Guid.NewGuid(), Agora, false, true, false)]);
        Result<IReadOnlyList<MinhaDesignacaoDto>> resultado = await ConsultarAsync();
        resultado.Value.Should().ContainSingle().Which.Banca.Should().BeNull();
    }

    [Fact]
    public async Task Handle_DuasDesignacoesDoMesmoProcesso_LeProcessoUmaVez()
    {
        Preparar([Linha(Guid.NewGuid(), Agora, false, true, false), Linha(Guid.NewGuid(), Agora, false, true, false)]);
        await ConsultarAsync();
        await _processos.Received(1).ObterVersaoAtualAsync(_processoId, Arg.Any<CancellationToken>());
        await _cadastros.Received(1).ListarParaLeituraAsync(_processoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SituacoesEDatas_OrdenaPorGrupoDataEId()
    {
        Guid primeiro = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid segundo = Guid.Parse("00000000-0000-0000-0000-000000000002");
        MinhaDesignacaoLida[] linhas = [Linha(Guid.NewGuid(), Agora.AddDays(-3), true, false, false),
            Linha(Guid.NewGuid(), Agora.AddDays(1), false, false, false), Linha(segundo, Agora, false, true, true),
            Linha(primeiro, Agora, false, true, false), Linha(Guid.NewGuid(), Agora.AddDays(-1), false, true, false)];
        Preparar(linhas);
        Result<IReadOnlyList<MinhaDesignacaoDto>> resultado = await ConsultarAsync();
        resultado.Value.Should().NotBeNull().And.HaveCount(5);
        resultado.Value?.Select(item => item.DesignacaoId).Should().Equal(primeiro, segundo, linhas[4].Id, linhas[1].Id, linhas[0].Id);
    }

    [Theory]
    [InlineData(null, "conta")]
    [InlineData("emissor", null)]
    public async Task Handle_IdentidadeIncompleta_RecusaAntesDaLeitura(string? emissor, string? conta)
    {
        _usuario.Issuer.Returns(emissor);
        _usuario.UserId.Returns(conta);
        Result<IReadOnlyList<MinhaDesignacaoDto>> resultado = await ConsultarAsync();
        resultado.IsFailure.Should().BeTrue();
        await _designacoes.DidNotReceive().ListarAsync(Arg.Any<PessoaDaBanca>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    private MinhaDesignacaoLida Linha(Guid id, DateTimeOffset inicio, bool revogada, bool vigente, bool substituida) =>
        new(id, _processoId, Guid.NewGuid(), "123", null, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Titular,
            inicio, null, revogada, vigente, substituida, false);

    private async Task<(Guid Banca, string Tipo, string Codigo, string Fase, EnvelopeReidratado Envelope)> PrepararBancaPublicadaAsync()
    {
        ProcessoSeletivo processo = ProcessoComCorrecaoIndependente.ComBancaDaEtapa(3);
        EnvelopeReidratado envelope = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);
        BancaDaEtapa banca = envelope.Configuracao.Avaliacao.Etapas.Single().Bancas.First();
        VersaoConfiguracao? versao = await ApoioDoFormularioApresentado.MockComVersaoVigente(_processoId, "{}")
            .ObterVersaoAtualAsync(_processoId, CancellationToken.None);
        _processos.ObterVersaoAtualAsync(_processoId, Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Success(envelope));
        Preparar([Linha(Guid.NewGuid(), Agora, false, true, false) with { BancaId = banca.Id }]);
        return (banca.Id, banca.Tipo.Nome, banca.Tipo.Codigo.Codigo(), envelope.Configuracao.Cronograma.CronogramaFases.Single(f => f.Codigo == processo.Etapas.Single().FaseCodigo).TipoFaseNome, envelope);
    }

    private void Preparar(IReadOnlyList<MinhaDesignacaoLida> linhas) =>
        _designacoes.ListarAsync(Arg.Any<PessoaDaBanca>(), Agora, Arg.Any<CancellationToken>()).Returns(linhas);

    private Task<Result<IReadOnlyList<MinhaDesignacaoDto>>> ConsultarAsync() =>
        new ListarMinhasDesignacoesQueryHandler(_designacoes, _processos, _codecs, _certames, _cadastros,
            _usuario, new Relogio()).Handle(new(), CancellationToken.None);

    private sealed class Relogio : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
