namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

/// <summary>A regra de divisão de votos é opcional, aceita um único código, cita valor e etapa na recusa e não muda a etapa quando recusa.</summary>
public sealed class EtapaProcessoRegraDeDivisaoDeVotosTests
{
    private const string Codigo = "RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA";

    private static EtapaProcesso Etapa() => EtapaProcesso.Criar(
        ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa("Heteroidentificação", CaraterEtapa.Eliminatoria, TipoEtapaSnapshot.Criar(
            Guid.CreateVersion7(), "HETEROIDENTIFICACAO", "Heteroidentificação", admitePontuacao: false, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, 1, null),
        new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;

    [Fact(DisplayName = "A etapa nova não declara regra de divisão de votos")]
    public void Etapa_Nova_NaoDeclara() => Etapa().RegraDeDivisaoDeVotos.Should().BeNull();

    [Fact(DisplayName = "O código oficial é guardado como a regra da etapa")]
    public void Definir_CodigoOficial_Guarda()
    {
        EtapaProcesso etapa = Etapa();

        etapa.DefinirRegraDeDivisaoDeVotos(Codigo).IsSuccess.Should().BeTrue();

        etapa.RegraDeDivisaoDeVotos.Should().Be(RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
    }

    [Fact(DisplayName = "Omitir a regra na gravação seguinte retira a que estava declarada")]
    public void Definir_Ausente_RetiraARegraAnterior()
    {
        EtapaProcesso etapa = Etapa();
        etapa.DefinirRegraDeDivisaoDeVotos(Codigo);

        etapa.DefinirRegraDeDivisaoDeVotos(null).IsSuccess.Should().BeTrue();

        etapa.RegraDeDivisaoDeVotos.Should().BeNull();
    }

    [Fact(DisplayName = "O código desconhecido é recusado com o código declarado, o campo, o valor e a etapa, e a regra anterior fica")]
    public void Definir_Desconhecido_RecusaSemMudarAEtapa()
    {
        EtapaProcesso etapa = Etapa();
        etapa.DefinirRegraDeDivisaoDeVotos(Codigo);

        Result recusa = etapa.DefinirRegraDeDivisaoDeVotos("OUTRA_REGRA");

        recusa.IsFailure.Should().BeTrue();
        FieldError erro = recusa.Errors.Single();
        (erro.Field, erro.Error.Code).Should().Be(("regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida));
        erro.Error.Message.Should().Contain("\"OUTRA_REGRA\"").And.Contain("\"Heteroidentificação\"");
        etapa.RegraDeDivisaoDeVotos.Should().Be(RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
    }

    [Theory(DisplayName = "O código fora da escrita oficial é recusado")]
    [InlineData("resultado_favoravel_a_pessoa_candidata")]
    [InlineData(" RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA")]
    [InlineData("")]
    public void Definir_FormaDiferenteDoCodigo_Recusa(string codigo) =>
        Etapa().DefinirRegraDeDivisaoDeVotos(codigo).IsFailure.Should().BeTrue();

    [Theory(DisplayName = "A citação do valor tem no máximo 60 caracteres contando as reticências")]
    [InlineData(60, 60, false)]
    [InlineData(61, 60, true)]
    [InlineData(200, 60, true)]
    public void Ler_ValorLongo_CitaNoMaximoSessentaCaracteres(int tamanho, int esperado, bool reticencias)
    {
        string valor = new('X', tamanho);

        string mensagem = RegraDeDivisaoDeVotosDaEtapa.Ler(valor, "Etapa").Errors.Single().Error.Message;

        string citado = mensagem.Split('"')[1];
        citado.Length.Should().Be(esperado);
        citado.EndsWith('…').Should().Be(reticencias);
    }
}
