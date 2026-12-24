namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

public sealed class LocalizacaoDaChamadaTests
{
    private readonly CenarioDoResultadoDaChamada _cenario = new();
    private readonly FaseCronograma _habilitacao = FaseDeHabilitacao();
    private readonly FaseCronograma _matricula = Fase(Matricula, "MATRICULA", 2, Guid.CreateVersion7(), UnidadesDeTeste.Cga);
    private readonly VersaoConfiguracao _versao;
    private readonly ChamadaPublicadaView _chamada;

    public LocalizacaoDaChamadaTests()
    {
        _versao = _cenario.Publicar(new(_habilitacao, _matricula));
        _chamada = _cenario.Chamar(_versao);
    }

    private Guid ProdutoId => _habilitacao.Produtos.Single().Id;

    [Fact(DisplayName = "O resultado encontrado traz a chamada, a versão que ela fixou, o produto e os convocados")]
    public async Task Localizar_Existente_DevolveTudo()
    {
        ConvocacaoView convocado = Convocado();
        _cenario.Convocacoes.DaChamadaAsync(_chamada.ChamadaId, Arg.Any<CancellationToken>()).Returns([convocado]);

        ChamadaLocalizada localizada = (await LocalizarAsync(_habilitacao.Id, _chamada.ChamadaId, ProdutoId)).Value!;

        localizada.Chamada.Should().Be(_chamada);
        localizada.Versao.Congelada.Should().BeSameAs(_versao);
        localizada.Produto.ItemId.Should().Be(ProdutoId);
        localizada.Convocados.Should().Equal(convocado);
    }

    [Fact(DisplayName = "Fase, chamada ou produto que não existe, ou de outra fase, dá a mesma recusa, sem ler convocados")]
    public async Task Localizar_ParteInexistente_MesmaRecusa()
    {
        DomainError[] recusas =
        [
            (await LocalizarAsync(Guid.CreateVersion7(), _chamada.ChamadaId, ProdutoId)).Error!,
            (await LocalizarAsync(_matricula.Id, _chamada.ChamadaId, ProdutoId)).Error!,
            (await LocalizarAsync(_habilitacao.Id, Guid.CreateVersion7(), ProdutoId)).Error!,
            (await LocalizarAsync(_habilitacao.Id, _chamada.ChamadaId, Guid.CreateVersion7())).Error!,
            (await LocalizarAsync(_habilitacao.Id, _chamada.ChamadaId, _matricula.Produtos.Single().Id)).Error!,
        ];

        recusas.Should().AllBeEquivalentTo(ResultadoDaChamadaErrors.NaoEncontrado());
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
    }

    [Fact(DisplayName = "A chamada excluída e a que ainda não foi publicada dão a mesma recusa")]
    public async Task Localizar_ExcluidaOuFutura_NaoEncontrado()
    {
        ChamadaPublicadaView futura = _cenario.Chamar(_versao, numero: 2);
        _cenario.Substituir(_chamada, _chamada with { Excluida = true });
        _cenario.Substituir(futura, futura with { PublicadaEm = _cenario.Agora.AddSeconds(1) });

        (await LocalizarAsync(_habilitacao.Id, _chamada.ChamadaId, ProdutoId)).Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        (await LocalizarAsync(_habilitacao.Id, futura.ChamadaId, ProdutoId)).Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
    }

    [Fact(DisplayName = "Depois da retificação, a fase é a da versão vigente e o produto é o da versão da chamada")]
    public async Task Localizar_DepoisDaRetificacao_UsaAFaseVigenteEOProdutoFixado()
    {
        FaseCronograma retificada = FaseDeHabilitacao(_habilitacao.TipoFaseOrigemId);
        _cenario.Publicar(new(retificada) { VigenteAPartirDe = Publicacao.AddDays(1) });

        (await LocalizarAsync(retificada.Id, _chamada.ChamadaId, ProdutoId)).Value!.Versao.Congelada.Should().BeSameAs(_versao);
        (await LocalizarAsync(retificada.Id, _chamada.ChamadaId, retificada.Produtos.Single().Id)).Error
            .Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
    }

    [Fact(DisplayName = "A versão da chamada que não pode ser lida é falha própria, e nunca resultado não encontrado")]
    public async Task Localizar_VersaoIlegivel_FalhaDaLeitura()
    {
        _cenario.Publicar(new(FaseDeHabilitacao(_habilitacao.TipoFaseOrigemId)) { VigenteAPartirDe = Publicacao.AddDays(1) });
        _cenario.TornarIlegivel(_versao);
        Guid faseVigente = (await _cenario.Vigentes.LerAsync(_cenario.ProcessoId, _cenario.Agora, CancellationToken.None))
            .Value!.Configuracao.Cronograma.CronogramaFases.Single().Id;

        (await LocalizarAsync(faseVigente, _chamada.ChamadaId, ProdutoId)).Error!.Code.Should().Be("EnvelopeCodec.ConteudoInvalido");
    }

    private Task<Result<ChamadaLocalizada>> LocalizarAsync(Guid faseId, Guid chamadaId, Guid produtoId) =>
        _cenario.Localizacao().LocalizarAsync(_cenario.ProcessoId, faseId, chamadaId, produtoId, CancellationToken.None);

    private ConvocacaoView Convocado() => new(
        Guid.CreateVersion7(), Guid.CreateVersion7(), _chamada.ChamadaId, _chamada.Numero, _cenario.ProcessoId, Habilitacao, _versao.Id,
        new PeriodoDeEnvioView(Publicacao, FimDoEnvio), new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "LB_EP", "Baixa renda e escola pública"));
}
