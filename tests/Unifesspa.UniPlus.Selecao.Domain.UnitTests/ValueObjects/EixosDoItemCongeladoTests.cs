namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EixosDoItemCongeladoTests
{
    private static readonly EixosDoItemCongelado Publicado = new("TEXTO", "CATALOGO", null, "PESSOAL", "OBRIGACAO_LEGAL", "Finalidade publicada.");

    public static TheoryData<EixosDoItemCongelado, string> Diferencas => new()
    {
        { Publicado with { TipoDeCampo = "DATA" }, "tipo de campo" },
        { Publicado with { OrigemValores = "OPCOES_DO_PROCESSO" }, "origem dos valores" },
        { Publicado with { Formato = "FORMATO" }, "formato" },
        { Publicado with { ClassificacaoProtecao = "SENSIVEL" }, "classificação de proteção" },
        { Publicado with { HipoteseLegal = "EXECUCAO_POLITICAS_PUBLICAS" }, "hipótese legal" },
        { Publicado with { FinalidadeTratamento = "Finalidade corrigida." }, "finalidade do tratamento" },
    };

    [Theory(DisplayName = "Cada um dos seis eixos identifica a diferença entre o publicado e o novo")]
    [MemberData(nameof(Diferencas))]
    public void Trocas_EixoDiferente_IdentificaOEixo(EixosDoItemCongelado novo, string eixo)
    {
        TrocaDeEixo? troca = EixosDoItemCongelado.Trocas("DADO", [Publicado], novo).Single();

        troca.Should().NotBeNull();
        troca!.Dado.Should().Be("DADO");
        troca.Eixo.Should().Be(eixo);
        troca.ParaErro().Code.Should().Be("Retificacao.EixoDoDadoJaColetadoAlterado");
    }

    [Fact(DisplayName = "A recusa da troca de eixo não repete o valor novo enviado e mantém o dado do candidato e o valor publicado")]
    public void ParaErro_NaoRepeteOValorNovo()
    {
        EixosDoItemCongelado novo = Publicado with { Formato = "FORMATO_NOVO_FICTICIO_ZETA" };

        DomainError erro = EixosDoItemCongelado.Trocas("DADO_FICTICIO_ALFA", [Publicado], novo).Single().ParaErro();

        erro.Code.Should().Be("Retificacao.EixoDoDadoJaColetadoAlterado");
        erro.Message.Should().NotContainEquivalentOf("ZETA").And.Contain("DADO_FICTICIO_ALFA");
    }

    [Fact(DisplayName = "Eixos iguais, inclusive formato nulo, não geram recusa")]
    public void Trocas_EixosIguais_NaoRecusa() =>
        EixosDoItemCongelado.Trocas("DADO", [Publicado], Publicado with { }).Should().BeEmpty();

    [Fact(DisplayName = "Retirar o formato publicado é troca de eixo")]
    public void Trocas_FormatoRetirado_Recusa()
    {
        TrocaDeEixo? troca = EixosDoItemCongelado.Trocas("DADO", [Publicado with { Formato = "FORMATO" }], Publicado).Single();

        troca.Should().Be(new TrocaDeEixo("DADO", "formato", "FORMATO"));
    }

    [Fact(DisplayName = "As diferenças seguem a ordem dos seis eixos")]
    public void Trocas_DoisEixosDiferentes_IdentificaAmbos()
    {
        EixosDoItemCongelado novo = Publicado with { OrigemValores = "OPCOES_DO_PROCESSO", FinalidadeTratamento = "Outra finalidade." };

        EixosDoItemCongelado.Trocas("DADO", [Publicado], novo).Select(static troca => troca.Eixo)
            .Should().Equal("origem dos valores", "finalidade do tratamento");
    }

    [Fact(DisplayName = "A comparação dos eixos usa igualdade ordinal")]
    public void Trocas_MaiusculasDiferentes_Recusa() =>
        EixosDoItemCongelado.Trocas("DADO", [Publicado], Publicado with { TipoDeCampo = "texto" }).Single().Eixo.Should().Be("tipo de campo");
}
