namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AtribuicaoDosCadastros;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDoMomentoDeAssumirTests
{
    private const string Documentos = "DOCUMENTOS";
    private const string Renda = "RENDA";
    private static readonly DateTimeOffset Fim = new(2027, 2, 10, 23, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset Aberto = Fim.AddDays(-1);
    private static readonly DateTimeOffset Encerrado = Fim.AddTicks(1);

    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly VersaoConfiguracao _daChamada = VersaoConfiguracao.Abrir(
        Guid.CreateVersion7(), Documento(), Guid.CreateVersion7(), "conta-de-teste", Fim.AddDays(-60));
    private readonly BancaDaEtapa _preAnalise = BancaDePreAnaliseDeTeste.Criar();
    private readonly CadastroNaBanca _cadastro;
    private readonly MomentoDeAssumirDeTeste _momento;

    public ConferenciaDoMomentoDeAssumirTests()
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, _daChamada.ProcessoSeletivoId, _daChamada.Id),
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), _preAnalise.Id, _preAnalise.Id, Aberto);
        _cadastro = new(AvaliacaoDaConvocacao.Do(encaminhamento), _daChamada.Id, encaminhamento.ChamadaId,
            encaminhamento.ConvocacaoId, encaminhamento.InscricaoId);
        _momento = new(_cadastro);
        _momento.Convocar(_daChamada.ProcessoSeletivoId, Fim);
        Publicar(BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Documentos));
    }

    [Fact]
    public async Task Conferir_EnviadoAteOUltimoInstanteDoPrazo_NaoRecusa()
    {
        _momento.Guardar(Documentos);

        (await ConferirAsync(Fim)).Should().BeEmpty();
    }

    [Fact]
    public async Task Conferir_EnviadoComOPrazoRecemEncerrado_RecusaPeloPrazo()
    {
        _momento.Guardar(Documentos);

        DomainError recusa = (await ConferirAsync(Encerrado)).Should().ContainSingle().Which;

        recusa.Code.Should().Be(PreAnaliseErrorCodes.PrazoEncerrado);
        recusa.Message.Should().Be("O prazo do formulário terminou, e não é mais possível pedir ou rever reenvio.");
    }

    [Fact]
    public async Task Conferir_NadaEnviado_RecusaPelaFaltaDeEnvio()
    {
        DomainError recusa = (await ConferirAsync(Aberto)).Should().ContainSingle().Which;

        recusa.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
        recusa.Message.Should().Be("Não há documentos enviados neste cadastro.");
    }

    [Fact]
    public async Task Conferir_NadaEnviadoEPrazoEncerrado_RecusaPelosDoisNaOrdemDoContrato() =>
        await ConferirRecusasAsync(Encerrado, PreAnaliseErrorCodes.PrazoEncerrado, AvaliacaoDaConvocacaoErrorCodes.SemEnvio);

    [Fact]
    public async Task Conferir_SoRascunho_NaoContaComoEnvio()
    {
        _momento.Guardar(Documentos, SituacaoDoPreenchimento.Rascunho);

        await ConferirRecusasAsync(Aberto, AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
    }

    [Fact]
    public async Task Conferir_EnvioDeOutraConvocacaoDaMesmaInscricao_NaoConta()
    {
        _momento.Guardar(Documentos, convocacaoId: Guid.CreateVersion7());

        await ConferirRecusasAsync(Aberto, AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
    }

    [Fact]
    public async Task Conferir_ConvocacaoExcluidaOuNaoPublicada_RecusaSoPelaFaltaDeEnvio()
    {
        _momento.Guardar(Documentos);
        _momento.Convocacoes.DaInscricaoAsync(default, default).ReturnsForAnyArgs([]);

        await ConferirRecusasAsync(Encerrado, AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
    }

    [Fact]
    public async Task Conferir_FimProrrogadoAntesDeTerminar_ValeONovoFim()
    {
        DateTimeOffset novoFim = Fim.AddDays(3);
        VersaoConfiguracao retificada = VersaoConfiguracao.Suceder(_daChamada, Documento(), Guid.CreateVersion7(), "conta-de-teste", Aberto);
        Publicar(BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Documentos, Fim));
        Ler(retificada, BancaDePreAnaliseDeTeste.Configuracao(_preAnalise, BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Documentos, novoFim)));
        _processos.ObterVersoesAsync(_daChamada.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([_daChamada, retificada]);
        _momento.Guardar(Documentos);

        (await ConferirAsync(novoFim)).Should().BeEmpty();
        await ConferirRecusasAsync(novoFim.AddTicks(1), PreAnaliseErrorCodes.PrazoEncerrado);
    }

    [Theory]
    [InlineData(new[] { Documentos, Renda }, 0, new string[0])]
    [InlineData(new[] { Documentos, Renda }, 1, new string[0])]
    [InlineData(new[] { Documentos, Renda }, 3, new[] { PreAnaliseErrorCodes.PrazoEncerrado })]
    [InlineData(new[] { Renda }, 1, new string[0])]
    [InlineData(new[] { Documentos }, 1, new[] { PreAnaliseErrorCodes.PrazoEncerrado })]
    [InlineData(new string[0], 1, new[] { AvaliacaoDaConvocacaoErrorCodes.SemEnvio })]
    [InlineData(new string[0], 3, new[] { PreAnaliseErrorCodes.PrazoEncerrado, AvaliacaoDaConvocacaoErrorCodes.SemEnvio })]
    public async Task Conferir_DoisFormulariosComFinsDiferentes_ValeOPrazoDoQueFoiEnviado(string[] enviados, int diasDepoisDoPrimeiroFim, string[] codigos)
    {
        Publicar(BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Documentos, Fim), new FormularioPedidoDeTeste(Renda, Fim.AddDays(2)));
        Array.ForEach(enviados, codigo => _momento.Guardar(codigo));

        await ConferirRecusasAsync(Fim.AddDays(diasDepoisDoPrimeiroFim), codigos);
    }

    [Fact]
    public async Task Conferir_DepoisDeEnviarOFormularioAindaAberto_PassaAAceitar()
    {
        Publicar(BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Documentos, Fim), new FormularioPedidoDeTeste(Renda, Fim.AddDays(2)));
        _momento.Guardar(Documentos);
        await ConferirRecusasAsync(Fim.AddDays(1), PreAnaliseErrorCodes.PrazoEncerrado);

        _momento.Guardar(Renda);

        (await ConferirAsync(Fim.AddDays(1))).Should().BeEmpty();
    }

    [Fact]
    public async Task Conferir_EtapaProdutora_SoConsideraOFormularioDela()
    {
        Publicar(new(null, "coleta", null), new FormularioPedidoDeTeste(Documentos, Fim, "coleta"), new FormularioPedidoDeTeste(Renda, Fim.AddDays(2), "outra_coleta"));
        _momento.Guardar(Renda);

        await ConferirRecusasAsync(Fim.AddDays(1), PreAnaliseErrorCodes.PrazoEncerrado, AvaliacaoDaConvocacaoErrorCodes.SemEnvio);

        _momento.Guardar(Documentos);
        (await ConferirAsync(Aberto)).Should().BeEmpty();
    }

    [Fact]
    public async Task Conferir_BancaQueDecideDuranteOEnvio_RecusaSemLerOQueFoiEnviado()
    {
        _momento.PublicarChamada(_daChamada.ProcessoSeletivoId, Fim);

        (await ConferirAsync(Aberto, BancaQueAvaliaCadastrosDeTeste.Criar())).Should().ContainSingle()
            .Which.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento);

        _momento.Convocacoes.ReceivedCalls().Should().BeEmpty();
        _momento.Preenchimentos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Conferir_BancaQueDecideDepoisDoEnvio_NaoRecusa()
    {
        _momento.PublicarChamada(_daChamada.ProcessoSeletivoId, Fim);

        (await ConferirAsync(Fim.AddDays(2), BancaQueAvaliaCadastrosDeTeste.Criar())).Should().BeEmpty();
    }

    [Fact]
    public async Task Conferir_VersaoDaChamadaIlegivel_InterrompeComoErro()
    {
        _codecs.Reidratar(_daChamada).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "Ilegível.")));

        await FluentActions.Awaiting(() => ConferirAsync(Aberto)).Should().ThrowAsync<InvalidOperationException>();
    }

    private static DocumentoCongelado Documento() =>
        new(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64));

    private void Publicar(VinculosDaPreAnalise vinculos, params FormularioPedidoDeTeste[] formularios)
    {
        Ler(_daChamada, BancaDePreAnaliseDeTeste.Configuracao(_preAnalise, vinculos, formularios));
        _processos.ObterVersoesAsync(_daChamada.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([_daChamada]);
        _processos.ClearReceivedCalls();
    }

    private void Ler(VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) =>
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);

    private async Task<IReadOnlyList<DomainError>> ConferirAsync(DateTimeOffset instante, BancaDaEtapa? banca = null) =>
        (await _momento.Conferencia(_processos, _codecs)
            .ConferirAsync(_daChamada.ProcessoSeletivoId, banca ?? _preAnalise, _cadastro, instante, CancellationToken.None)).Value!;

    private async Task ConferirRecusasAsync(DateTimeOffset instante, params string[] codigos) =>
        (await ConferirAsync(instante)).Select(static recusa => recusa.Code).Should().Equal(codigos);
}
