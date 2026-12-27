namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ManifestacoesDeInteresse;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

public sealed class ObterManifestacaoDoCandidatoQueryHandlerTests
{
    [Theory(DisplayName = "A situação da chamada segue o prazo dela, com o número, o início e o fim")]
    [InlineData(1, 5, SituacaoDaChamadaDoCandidato.AindaNaoAberto)]
    [InlineData(-1, 5, SituacaoDaChamadaDoCandidato.Aberto)]
    [InlineData(-5, -1, SituacaoDaChamadaDoCandidato.Encerrado)]
    public async Task Consultar_ComPrazo_DizASituacao(int inicio, int fim, SituacaoDaChamadaDoCandidato situacao)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, inicio, fim);

        ManifestacaoDeInteresseDoCandidatoDto dto = (await cenario.ConsultarAsync()).Value!;

        dto.SituacaoSemChamada.Should().BeNull();
        dto.Curso.Should().Be(new CursoDaManifestacaoDto(cenario.OfertaId, cenario.NomeDaOferta));
        dto.Chamadas.Should().Equal(Chamada(prazo, situacao));
    }

    [Theory(DisplayName = "Sem prazo, a lista vem vazia e a consulta diz se a manifestação não é prevista ou se falta definir o prazo")]
    [InlineData(null, SituacaoSemChamadaComPrazo.NaoPrevista)]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada, SituacaoSemChamadaComPrazo.SemPrazoDefinido)]
    public async Task Consultar_SemPrazo_DizASituacao(ManifestacaoDeInteresse? declaracao, SituacaoSemChamadaComPrazo situacao)
    {
        ManifestacaoDeInteresseDoCandidatoDto dto = (await new CenarioDaManifestacaoDoCandidato(declaracao).ConsultarAsync()).Value!;

        dto.SituacaoSemChamada.Should().Be(CodigoComRotulo<SituacaoSemChamadaComPrazo>.De(situacao));
        dto.Chamadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com dois prazos abertos, as duas chamadas aparecem, em ordem de número")]
    public async Task Consultar_DoisAbertos_ListaOsDois()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse segundo = cenario.ComPrazo(2, -1, 3);
        PrazoDaManifestacaoDeInteresse primeiro = cenario.ComPrazo(1, -5, 5);

        (await cenario.ConsultarAsync()).Value!.Chamadas.Should().Equal(
            Chamada(primeiro, SituacaoDaChamadaDoCandidato.Aberto), Chamada(segundo, SituacaoDaChamadaDoCandidato.Aberto));
    }

    [Theory(DisplayName = "A 1ª confirmada continua confirmada, com o comprovante, ao lado da 2ª aberta, com o prazo aberto ou encerrado")]
    [InlineData(5)]
    [InlineData(-2)]
    public async Task Consultar_PrimeiraConfirmadaESegundaAberta(int fim)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse primeiro = cenario.ComPrazo(1, -10, fim);
        PrazoDaManifestacaoDeInteresse segundo = cenario.ComPrazo(2, -1, 8);
        ManifestacaoDeInteresseRecebida confirmacao = cenario.JaConfirmada(primeiro);

        (await cenario.ConsultarAsync()).Value!.Chamadas.Should().Equal(
            Chamada(primeiro, SituacaoDaChamadaDoCandidato.Confirmada, Comprovante(cenario, confirmacao)),
            Chamada(segundo, SituacaoDaChamadaDoCandidato.Aberto));
        await cenario.Processos.Received(1).ObterNomeAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O prazo adiado depois da confirmação aparece uma vez, com as datas novas e o mesmo comprovante")]
    public async Task Consultar_AdiadoDepoisDaConfirmacao_UmItem()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, -10, 5);
        ManifestacaoDeInteresseRecebida confirmacao = cenario.JaConfirmada(prazo);
        PrazoDaManifestacaoDeInteresse adiado = cenario.Adiar(prazo, 9);

        (await cenario.ConsultarAsync()).Value!.Chamadas.Should().Equal(
            Chamada(adiado, SituacaoDaChamadaDoCandidato.Confirmada, Comprovante(cenario, confirmacao)));
    }

    [Fact(DisplayName = "A confirmação de outra inscrição não aparece")]
    public async Task Consultar_ConfirmacaoDeOutraInscricao_NaoAparece()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, -1, 5);
        cenario.JaConfirmada(prazo);
        cenario.Inscrever(SituacaoInscricao.Enviada);

        (await cenario.ConsultarAsync()).Value!.Chamadas.Should().Equal(Chamada(prazo, SituacaoDaChamadaDoCandidato.Aberto));
    }

    [Fact(DisplayName = "Com duas opções e sem indicação, a consulta não aponta curso; com a indicação, aponta o indicado")]
    public async Task Consultar_DuasOpcoes_SoOIndicado()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        Guid segunda = Guid.CreateVersion7();
        cenario.Inscrever(SituacaoInscricao.Enviada, segundaOpcao: segunda);
        (await cenario.ConsultarAsync()).Value!.Curso.Should().BeNull();

        cenario.Inscrever(SituacaoInscricao.Enviada, segundaOpcao: segunda, listaDeEspera: segunda);
        (await cenario.ConsultarAsync()).Value!.Curso.Should().Be(new CursoDaManifestacaoDto(segunda, null), "a versão da inscrição não nomeia esta oferta");
    }

    [Fact(DisplayName = "O rascunho responde como a inscrição que não existe, sem ler prazo nem confirmação")]
    public async Task Consultar_Rascunho_NaoEncontrada()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.Inscrever(SituacaoInscricao.Rascunho);

        (await cenario.ConsultarAsync()).Error.Should().Be(Inscricao.NaoEncontrada);

        cenario.Prazos.ReceivedCalls().Should().BeEmpty();
        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "Cada chamada diz se o processo pede a manifestação uma só vez ou a cada chamada, inclusive a confirmada")]
    [InlineData(ManifestacaoDeInteresse.UmaVez)]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada)]
    public async Task Consultar_ComPrazo_DizComoSeManifesta(ManifestacaoDeInteresse declaracao)
    {
        CenarioDaManifestacaoDoCandidato cenario = new(declaracao);
        cenario.JaConfirmada(cenario.ComPrazo(1, -10, -1));
        cenario.ComPrazo(2, -1, 8);

        (await cenario.ConsultarAsync()).Value!.Chamadas.Select(static chamada => chamada.ManifestacaoDeInteresse)
            .Should().Equal(Regra(declaracao), Regra(declaracao));
    }

    [Fact(DisplayName = "Prazos de versões diferentes trazem cada um a regra da própria, e o adiado conserva a dele")]
    public async Task Consultar_PrazosDeVersoesDiferentes_CadaUmComASuaRegra()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse primeiro = cenario.ComPrazo(1, -5, 5);
        cenario.Retificar(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        cenario.ComPrazo(2, -1, 8);
        cenario.Adiar(primeiro, 9);

        (await cenario.ConsultarAsync()).Value!.Chamadas.Select(static chamada => chamada.ManifestacaoDeInteresse)
            .Should().Equal(Regra(ManifestacaoDeInteresse.UmaVez), Regra(ManifestacaoDeInteresse.ConfirmaACadaChamada));
    }

    [Fact(DisplayName = "Dois prazos da mesma versão leem a versão uma só vez")]
    public async Task Consultar_PrazosDaMesmaVersao_UmaLeitura()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -5, 5);
        cenario.ComPrazo(2, -1, 8);

        (await cenario.ConsultarAsync()).IsSuccess.Should().BeTrue();

        await cenario.Processos.ReceivedWithAnyArgs(1).ObterVersaoDoProcessoAsync(default, default, default);
    }

    private static CodigoComRotulo<ManifestacaoDeInteresse> Regra(ManifestacaoDeInteresse declaracao) =>
        CodigoComRotulo<ManifestacaoDeInteresse>.De(declaracao);

    private static ChamadaDaManifestacaoDoCandidatoDto Chamada(PrazoDaManifestacaoDeInteresse prazo, SituacaoDaChamadaDoCandidato situacao,
        ComprovanteDaManifestacaoDto? comprovante = null) =>
        new(prazo.NumeroDaChamada.Valor, prazo.Inicio, prazo.Fim, CodigoComRotulo<SituacaoDaChamadaDoCandidato>.De(situacao),
            Regra(ManifestacaoDeInteresse.UmaVez), comprovante);

    private static ComprovanteDaManifestacaoDto Comprovante(CenarioDaManifestacaoDoCandidato cenario, ManifestacaoDeInteresseRecebida confirmacao) =>
        new(confirmacao.Id, "000001", cenario.ProcessoId, CenarioDaManifestacaoDoCandidato.NomeDoProcesso, confirmacao.NumeroDaChamada.Valor,
            new CursoDaManifestacaoDto(cenario.OfertaId, cenario.NomeDaOferta), confirmacao.ConfirmadaEm);
}
