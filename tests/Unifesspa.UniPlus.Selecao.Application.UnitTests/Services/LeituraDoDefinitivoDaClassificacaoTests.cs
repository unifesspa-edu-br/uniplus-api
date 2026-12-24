namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static CenarioDoDefinitivoDaClassificacao;

public sealed class LeituraDoDefinitivoDaClassificacaoTests
{
    private readonly CenarioDoDefinitivoDaClassificacao _cenario = new();

    [Fact(DisplayName = "Com o preliminar publicado e o definitivo não, responde não publicado")]
    public async Task Ler_SoOPreliminar_NaoPublicado()
    {
        _cenario.PublicarComCalculo(_cenario.Preliminar.Id);

        (await LerAsync()).Should().Be(new ResultadoPublicadoDoItem.NaoPublicado());
    }

    [Fact(DisplayName = "O definitivo da fase publicado com cálculo informa o ato e o cálculo")]
    public async Task Ler_DefinitivoDaFase_ComCalculo()
    {
        ResultadoPublicadoDoItem.ComCalculo publicado = _cenario.PublicarComCalculo(_cenario.Definitivo.Id);

        (await LerAsync()).Should().Be(publicado);
    }

    [Fact(DisplayName = "O definitivo publicado sem cálculo ligado informa só o ato")]
    public async Task Ler_DefinitivoSemLigacao_SemCalculo()
    {
        AtoDoProcesso ato = _cenario.Edital.Publicar(CenarioDosProdutosPrevistos.Materia, _cenario.Definitivo.Id);

        (await LerAsync()).Should().Be(new ResultadoPublicadoDoItem.SemCalculo(ato.Id));
    }

    [Fact(DisplayName = "Quando a etapa decide a classificação, vale o definitivo dela")]
    public async Task Ler_DefinitivoDaEtapa_ComCalculo()
    {
        ProdutoDaEtapa daEtapa = ProdutoDaEtapa.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Definitivo);
        EtapaProcesso etapa = CenarioDosProdutosPrevistos.Etapa("Prova", "RESULTADO", daEtapa);
        etapa.DefinirTiposDeDecisao(["CLASSIFICACAO"]).IsSuccess.Should().BeTrue();
        _cenario.Edital.Cronograma([FaseDoResultado()], [etapa]);
        ResultadoPublicadoDoItem.ComCalculo publicado = _cenario.PublicarComCalculo(daEtapa.Id);

        (await LerAsync()).Should().Be(publicado);
    }

    [Fact(DisplayName = "O definitivo de fase que não decide a classificação não conta, mesmo publicado")]
    public async Task Ler_DefinitivoDeOutraDecisao_NaoPublicado()
    {
        _cenario.Edital.Cronograma([FaseDoResultado(_cenario.Preliminar, _cenario.Definitivo)], []);
        _cenario.PublicarComCalculo(_cenario.Definitivo.Id);

        (await LerAsync()).Should().Be(new ResultadoPublicadoDoItem.NaoPublicado());
    }

    [Fact(DisplayName = "O edital com dois definitivos da classificação interrompe a leitura, e a mensagem diz o processo e quantos são")]
    public async Task Ler_DoisDefinitivos_Interrompe()
    {
        ProdutoDaFase outro = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.OutraMateria, PapelDaPublicacaoPrevista.Definitivo);
        _cenario.Edital.Cronograma([Decidindo(FaseDoResultado(_cenario.Definitivo, outro))], []);

        (await FluentActions.Awaiting(LerAsync).Should().ThrowAsync<InvalidOperationException>())
            .WithMessage($"*{_cenario.ProcessoId}*2 resultados definitivos*");
    }

    [Fact(DisplayName = "A versão vigente que não se lê interrompe a leitura, em vez de responder não publicado")]
    public async Task Ler_VersaoIlegivel_Interrompe()
    {
        _cenario.Edital.Codecs.LeAVersao(CenarioDosProdutosPrevistos.Versao).Returns(false);

        (await FluentActions.Awaiting(LerAsync).Should().ThrowAsync<InvalidOperationException>())
            .WithMessage($"*{ErrosCodecEnvelope.VersaoDesconhecida}*");
    }

    [Fact(DisplayName = "Os ciclos que não se leem interrompem a leitura, em vez de responder não publicado")]
    public async Task Ler_CiclosIlegiveis_Interrompe()
    {
        VersaoConfiguracao ilegivel = ApoioDaListaDeInscricoes.NovaVersao(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Versao);
        _cenario.Edital.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([ilegivel]);
        _cenario.Edital.Codecs.Reidratar(ilegivel)
            .Returns(Result<EnvelopeReidratado>.Failure(new DomainError(ErrosCodecEnvelope.IntegridadeViolada, "Hash diferente.")));

        (await FluentActions.Awaiting(LerAsync).Should().ThrowAsync<InvalidOperationException>())
            .WithMessage($"*{ErrosCodecEnvelope.IntegridadeViolada}*");
    }

    private Task<ResultadoPublicadoDoItem> LerAsync() => _cenario.Leitura.LerAsync(_cenario.ProcessoId, CancellationToken.None);
}
