namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Manifestacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using static PrazosDeTeste;

public sealed class ConferenciaDaConfirmacaoDeInteresseTests
{
    [Fact(DisplayName = "Sem prazo registrado e sem manifestação prevista, a recusa diz que o processo não a prevê")]
    public void SemPrazoENaoPrevista_Recusa() =>
        Recusa(null, null, Inicio).Code.Should().Be(ManifestacaoDeInteresseErrorCodes.NaoPrevista);

    [Fact(DisplayName = "Com prazo registrado, só as datas decidem, mesmo que a retificação tenha retirado a manifestação")]
    public void ComPrazoENaoPrevista_SoAsDatasDecidem()
    {
        Conferir(null, Prazo(), Inicio).IsSuccess.Should().BeTrue();
        Recusa(null, Prazo(), DepoisDoFim).Code.Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoEncerrado);
    }

    [Fact(DisplayName = "Prevista e sem prazo registrado, a recusa diz que o prazo ainda não foi definido")]
    public void SemPrazo_Recusa() =>
        Recusa(ManifestacaoDeInteresse.UmaVez, null, Inicio).Code.Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoNaoDefinido);

    [Fact(DisplayName = "Antes do início, a recusa diz quando o prazo começa, quando termina e o fuso")]
    public void AntesDoInicio_Recusa()
    {
        DomainError recusa = Recusa(ManifestacaoDeInteresse.UmaVez, Prazo(), AntesDoInicio);

        recusa.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoAindaNaoAberto);
        recusa.Message.Should().Contain("começa em 29/01/2027 às 12h00 e vai até 12/02/2027 às 23h59, no horário de Belém (PA)");
    }

    [Fact(DisplayName = "Depois do fim, a recusa diz a data-limite, o fuso, a perda do direito e onde ver as regras de recurso")]
    public void DepoisDoFim_Recusa()
    {
        DomainError recusa = Recusa(ManifestacaoDeInteresse.UmaVez, Prazo(), DepoisDoFim);

        recusa.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoEncerrado);
        recusa.Message.Should().Contain("terminou em 12/02/2027 às 23h59, no horário de Belém (PA)")
            .And.Contain("perde o direito de concorrer às vagas remanescentes")
            .And.Contain("Consulte no edital do processo seletivo as regras de recurso");
    }

    [Fact(DisplayName = "No início e no fim do prazo, a confirmação é aceita")]
    public void NasBordasDoPrazo_Aceita()
    {
        PrazoDaManifestacaoDeInteresse prazo = Prazo();

        Conferir(ManifestacaoDeInteresse.UmaVez, prazo, Inicio).Value.Should().BeSameAs(prazo);
        Conferir(ManifestacaoDeInteresse.ConfirmaACadaChamada, prazo, Fim).Value.Should().BeSameAs(prazo);
    }

    [Theory(DisplayName = "Quem já foi convocado recebe só a recusa de convocado, com o prazo por abrir, aberto ou encerrado")]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Convocada_RecusaAntesDoPeriodo(int posicao)
    {
        DateTimeOffset agora = posicao switch { < 0 => AntesDoInicio, 0 => Inicio, _ => DepoisDoFim };

        Result<PrazoDaManifestacaoDeInteresse> resultado = ConferenciaDaConfirmacaoDeInteresse.Conferir(
            declaracao: null, Prazo(), impedidaPelaConvocacao: true, agora, Belem);

        resultado.Errors.Should().ContainSingle().Which.Error.Should().Be(new DomainError(
            ManifestacaoDeInteresseErrorCodes.InscricaoJaConvocada,
            "Você já foi convocado neste processo seletivo e não precisa confirmar o interesse. Acompanhe a sua convocação."));
    }

    [Theory(DisplayName = "Só o processo que pede a manifestação uma vez recusa quem já foi convocado")]
    [InlineData(ManifestacaoDeInteresse.UmaVez, true)]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada, false)]
    public void ConvocadoNaoConfirma_SegueADeclaracao(ManifestacaoDeInteresse declaracao, bool naoConfirma) =>
        ChamadaDaManifestacao.ConvocadoNaoConfirma(declaracao).Should().Be(naoConfirma);

    private static DomainError Recusa(ManifestacaoDeInteresse? declaracao, PrazoDaManifestacaoDeInteresse? prazo, DateTimeOffset agora) =>
        Conferir(declaracao, prazo, agora).Errors.Should().ContainSingle().Which.Error;

    private static Result<PrazoDaManifestacaoDeInteresse> Conferir(
        ManifestacaoDeInteresse? declaracao, PrazoDaManifestacaoDeInteresse? prazo, DateTimeOffset agora) =>
        ConferenciaDaConfirmacaoDeInteresse.Conferir(declaracao, prazo, impedidaPelaConvocacao: false, agora, Belem);
}
