namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Manifestacao.PrazosDeTeste;

public sealed class ManifestacaoDeInteresseRecebidaTests
{
    private static readonly Guid InscricaoId = Guid.Parse("00000000-0000-0000-0000-000000000003");

    [Fact(DisplayName = "A confirmação guarda a inscrição, a conta, o instante e o prazo usado, com o processo e a chamada dele")]
    public void Registrar_GuardaOsDados()
    {
        PrazoDaManifestacaoDeInteresse prazo = Prazo(chamada: 2);

        ManifestacaoDeInteresseRecebida recebida = ManifestacaoDeInteresseRecebida.Registrar(prazo, InscricaoId, Conta, Fim);

        recebida.Should().BeEquivalentTo(new
        {
            ProcessoSeletivoId = ProcessoId,
            InscricaoId,
            PrazoId = prazo.Id,
            prazo.NumeroDaChamada,
            ConfirmadaPor = Conta,
            ConfirmadaEm = Fim,
        });
    }

    [Fact(DisplayName = "Fora do prazo não se registra confirmação")]
    public void Registrar_ForaDoPrazo_Lanca()
    {
        RegistrarEm(AntesDoInicio).Should().Throw<ArgumentOutOfRangeException>();
        RegistrarEm(DepoisDoFim).Should().Throw<ArgumentOutOfRangeException>();
    }

    private static Action RegistrarEm(DateTimeOffset instante) =>
        () => ManifestacaoDeInteresseRecebida.Registrar(Prazo(), InscricaoId, Conta, instante);
}
