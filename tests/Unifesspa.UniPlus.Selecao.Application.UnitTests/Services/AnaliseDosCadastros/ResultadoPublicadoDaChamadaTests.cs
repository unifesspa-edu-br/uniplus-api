namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ResultadoPublicadoDaChamadaTests
{
    private const string Materia = CenarioDosProdutosPrevistos.Materia;

    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly Guid _tipoFaseDaBanca = Guid.CreateVersion7();
    private readonly Guid _chamadaId = Guid.CreateVersion7();
    private readonly Guid _bancaId = Guid.CreateVersion7();
    private readonly (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) _daFase = CenarioDosProdutosPrevistos.Par();
    private readonly ProdutoDaFase _deOutraFase = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
    private readonly ProdutoDaEtapa _daEtapa = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
    private readonly ProdutoDaEtapa _deOutraEtapa = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
    private readonly EtapaProcesso _etapaDaBanca;

    public ResultadoPublicadoDaChamadaTests()
    {
        _etapaDaBanca = CenarioDosProdutosPrevistos.Etapa("Análise documental", "HABILITACAO", _daEtapa);
        _cenario.Cronograma(
            [
                CenarioDosProdutosPrevistos.FaseDeOrigem(_tipoFaseDaBanca, "HABILITACAO", 1, _daFase.Preliminar, _daFase.Definitivo),
                CenarioDosProdutosPrevistos.Fase("MATRICULA", 2, _deOutraFase),
            ],
            [_etapaDaBanca, CenarioDosProdutosPrevistos.Etapa("Entrevista", "HABILITACAO", _deOutraEtapa)]);
    }

    [Fact(DisplayName = "Sem publicação, o resultado da chamada não saiu")]
    public async Task SemPublicacao_NaoPublicado() => (await PublicadoAsync()).Should().BeFalse();

    [Theory(DisplayName = "O resultado preliminar ou definitivo da fase, publicado para a chamada inteira, conta")]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public async Task ResultadoDaFaseDaChamadaInteira_Publicado(PapelDaPublicacaoPrevista papel)
    {
        Publicar(papel == PapelDaPublicacaoPrevista.Preliminar ? _daFase.Preliminar.Id : _daFase.Definitivo.Id, _chamadaId, bancaId: null);

        (await PublicadoAsync()).Should().BeTrue();
    }

    [Fact(DisplayName = "O resultado da etapa publicado para a banca conta")]
    public async Task ResultadoDaEtapaDaBanca_Publicado()
    {
        Publicar(_daEtapa.Id, _chamadaId, _bancaId);

        (await PublicadoAsync()).Should().BeTrue();
    }

    [Theory(DisplayName = "O resultado publicado pela banca do edital vale para a que a unidade cadastrou ao lado dela, e só para essa")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResultadoDaOrigem_ValeParaACadastrada(bool publicadoPelaOrigem)
    {
        Guid origem = Guid.CreateVersion7();
        _cenario.Processos.ListarBancasNoCadastroDaUnidadeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(_bancaId, origem, null)]);
        Publicar(_daEtapa.Id, _chamadaId, publicadoPelaOrigem ? origem : Guid.CreateVersion7());

        (await PublicadoAsync()).Should().Be(publicadoPelaOrigem);
    }

    [Fact(DisplayName = "A publicação de outra chamada não conta")]
    public async Task OutraChamada_NaoPublicado()
    {
        Publicar(_daFase.Definitivo.Id, Guid.CreateVersion7(), bancaId: null);

        (await PublicadoAsync()).Should().BeFalse();
    }

    [Fact(DisplayName = "A publicação de outra banca da mesma chamada não conta")]
    public async Task OutraBanca_NaoPublicado()
    {
        Publicar(_daFase.Definitivo.Id, _chamadaId, Guid.CreateVersion7());

        (await PublicadoAsync()).Should().BeFalse();
    }

    [Fact(DisplayName = "O resultado de outra fase ou de outra etapa não conta")]
    public async Task OutroLugar_NaoPublicado()
    {
        Publicar(_deOutraFase.Id, _chamadaId, bancaId: null);
        Publicar(_deOutraEtapa.Id, _chamadaId, _bancaId);

        (await PublicadoAsync()).Should().BeFalse();
    }

    [Fact(DisplayName = "A banca da fase, sem etapa, não considera o resultado de uma etapa")]
    public async Task BancaDaFase_IgnoraResultadoDaEtapa()
    {
        Publicar(_daEtapa.Id, _chamadaId, _bancaId);

        (await VerificarAsync(etapaId: null, await _cenario.VigenteAsync())).Value.Should().BeFalse();
    }

    [Fact(DisplayName = "O resultado publicado sem chamada vale para todas as chamadas")]
    public async Task PublicacaoSemChamada_Publicado()
    {
        _cenario.Publicar(Materia, _daFase.Definitivo.Id);

        (await PublicadoAsync()).Should().BeTrue();
    }

    [Fact(DisplayName = "Ciclos que não podem ser lidos são falha, e nunca resultado não publicado")]
    public async Task CiclosIlegiveis_Falha()
    {
        ConfiguracaoVigente vigente = await _cenario.VigenteAsync();
        TornarVersaoIlegivel();

        Result<bool> resposta = await VerificarAsync(_etapaDaBanca.Id, vigente);

        resposta.IsFailure.Should().BeTrue();
    }

    private void TornarVersaoIlegivel()
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            _cenario.ProcessoId, new Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado([1], CenarioDosProdutosPrevistos.Versao, "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", CenarioDosProdutosPrevistos.Agora);
        _cenario.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([versao]);
        _cenario.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("Teste.Ilegivel", "Versão ilegível.")));
    }

    private void Publicar(Guid produtoId, Guid chamadaId, Guid? bancaId) =>
        _cenario.Publicar(Materia, produtoId: null, publicacao: PublicacaoDoItemDoEdital.Original(
            _cenario.ItensDoCronograma[produtoId], PublicacaoDoItemDoEdital.PrimeiroCiclo,
            contexto: new ContextoDaPublicacao(chamadaId, Guid.CreateVersion7(), bancaId)));

    private async Task<bool> PublicadoAsync() => (await VerificarAsync(_etapaDaBanca.Id, await _cenario.VigenteAsync())).Value;

    private Task<Result<bool>> VerificarAsync(Guid? etapaId, ConfiguracaoVigente vigente) =>
        new ResultadoPublicadoDaChamada(new LeituraDosCiclosDosItens(
                _cenario.Atos, new DeclaracoesDeCicloNovoDasVersoes(_cenario.Processos, _cenario.Codecs)))
            .VerificarAsync(
                new BancaNaChamada(_cenario.ProcessoId, _chamadaId, _bancaId, _tipoFaseDaBanca, etapaId), vigente, CancellationToken.None);
}
