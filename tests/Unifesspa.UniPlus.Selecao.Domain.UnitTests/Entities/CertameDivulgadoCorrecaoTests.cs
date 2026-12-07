namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CertameDivulgadoCorrecaoTests
{
    private static readonly DateTimeOffset Divulgacao = new(2027, 1, 15, 10, 0, 0, TimeSpan.FromHours(-3));

    [Theory(DisplayName = "A correção é retificação quando o ato que corrige cria versão de configuração, e errata nos demais casos")]
    [InlineData(2, NaturezaDaCorrecao.Retificacao)]
    [InlineData(null, NaturezaDaCorrecao.Errata)]
    public void AbrirEntradaDoAto_CorrigePublicacao_RegistraNatureza(int? versao, NaturezaDaCorrecao natureza)
    {
        CertameDivulgado divulgado = Novo();
        Guid original = Guid.CreateVersion7();
        Guid corretor = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(original));
        divulgado.AbrirEntradaDoAto(new(corretor, versao, "Correção", "12", original, null, new DateOnly(2026, 12, 10)));
        divulgado.AtosDivulgados[0].CorrigidaPor.Should().Be(new CorrecaoDoAto(corretor, "Correção", "12", natureza));
        divulgado.AtosDivulgados[1].CorrigidaPor.Should().BeNull();
    }

    [Fact(DisplayName = "Em correções em sequência, cada publicação aponta a que a corrigiu diretamente")]
    public void AbrirEntradaDoAto_CorrecoesSucessivas_RegistraCorrecaoDireta()
    {
        CertameDivulgado divulgado = Novo();
        Guid edital = Guid.CreateVersion7();
        Guid primeira = Guid.CreateVersion7();
        Guid segunda = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(edital));
        divulgado.AbrirEntradaDoAto(new(primeira, 2, "Retificação", null, edital, null, new DateOnly(2026, 12, 10)));
        divulgado.AbrirEntradaDoAto(new(segunda, 3, "Retificação", null, primeira, null, new DateOnly(2026, 12, 10)));
        divulgado.AtosDivulgados[0].CorrigidaPor.Should().Be(new CorrecaoDoAto(primeira, "Retificação", null, NaturezaDaCorrecao.Retificacao));
        divulgado.AtosDivulgados[1].CorrigidaPor.Should().Be(new CorrecaoDoAto(segunda, "Retificação", null, NaturezaDaCorrecao.Retificacao));
        divulgado.AtosDivulgados[2].CorrigidaPor.Should().BeNull();
    }

    [Fact(DisplayName = "O ato que não corrige nem substitui não marca nenhuma publicação")]
    public void AbrirEntradaDoAto_SemRelacao_NaoMarcaEntradas()
    {
        CertameDivulgado divulgado = Novo();
        divulgado.AbrirEntradaDoAto(Ato(Guid.CreateVersion7()));
        divulgado.AbrirEntradaDoAto(Ato(Guid.CreateVersion7()));
        divulgado.AtosDivulgados.Should().OnlyContain(entrada => entrada.CorrigidaPor == null && entrada.SubstituidaPor == null);
    }

    [Fact(DisplayName = "O resultado publicado de novo em novo ciclo marca a substituição, e não a correção")]
    public void AbrirEntradaDoAto_SubstituiResultado_RegistraSubstituicao()
    {
        CertameDivulgado divulgado = Novo();
        Guid original = Guid.CreateVersion7();
        Guid substituto = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(original));
        divulgado.AbrirEntradaDoAto(new(substituto, null, "Resultado", "2", null, original, new DateOnly(2026, 12, 10)));
        divulgado.AtosDivulgados[0].SubstituidaPor.Should().Be(new SubstituicaoDoAto(substituto, "Resultado", "2", new DateOnly(2026, 12, 10)));
        divulgado.AtosDivulgados[0].CorrigidaPor.Should().BeNull();
        divulgado.AtosDivulgados[1].SubstituidaPor.Should().BeNull();
    }

    [Fact(DisplayName = "Corrigir publicação sem entrada na divulgação é erro de programação")]
    public void AbrirEntradaDoAto_CorrigePublicacaoSemEntrada_Lanca() =>
        RelacaoComPublicacaoSemEntradaLanca(Correcao);

    [Fact(DisplayName = "Substituir publicação sem entrada na divulgação é erro de programação")]
    public void AbrirEntradaDoAto_SubstituiPublicacaoSemEntrada_Lanca() =>
        RelacaoComPublicacaoSemEntradaLanca(Substituicao);

    [Fact(DisplayName = "Corrigir de novo a mesma publicação é erro de programação")]
    public void AbrirEntradaDoAto_CorrigePublicacaoJaCorrigida_Lanca() =>
        RelacaoRepetidaLanca(Correcao);

    [Fact(DisplayName = "Substituir de novo a mesma publicação é erro de programação")]
    public void AbrirEntradaDoAto_SubstituiPublicacaoJaSubstituida_Lanca() =>
        RelacaoRepetidaLanca(Substituicao);

    private static void RelacaoComPublicacaoSemEntradaLanca(Func<Guid, AtoADivulgar> relacionado)
    {
        CertameDivulgado divulgado = Novo();
        AtoADivulgar ato = relacionado(Guid.CreateVersion7());
        Action abrir = () => divulgado.AbrirEntradaDoAto(ato);
        abrir.Should().Throw<InvalidOperationException>().WithMessage("*não tem entrada*");
        divulgado.AtosDivulgados.Should().BeEmpty();
    }

    private static void RelacaoRepetidaLanca(Func<Guid, AtoADivulgar> relacionado)
    {
        CertameDivulgado divulgado = Novo();
        Guid anterior = Guid.CreateVersion7();
        divulgado.AbrirEntradaDoAto(Ato(anterior));
        divulgado.AbrirEntradaDoAto(relacionado(anterior));
        Action abrir = () => divulgado.AbrirEntradaDoAto(relacionado(anterior));
        abrir.Should().Throw<InvalidOperationException>().WithMessage("*já foi*");
        divulgado.AtosDivulgados.Should().HaveCount(2);
    }

    private static AtoADivulgar Ato(Guid id) => new(id, 1, "Edital", null, null, null, new DateOnly(2026, 12, 10));

    private static AtoADivulgar Correcao(Guid anterior) =>
        new(Guid.CreateVersion7(), null, "Errata", null, anterior, null, new DateOnly(2026, 12, 10));

    private static AtoADivulgar Substituicao(Guid anterior) =>
        new(Guid.CreateVersion7(), null, "Resultado", null, null, anterior, new DateOnly(2026, 12, 10));

    private static CertameDivulgado Novo() =>
        CertameDivulgado.Criar(Guid.CreateVersion7(), new(1, Guid.CreateVersion7(), "hash", "1", "{}", Divulgacao),
            new("processo", "Processo", null, [], Divulgacao, Divulgacao));
}
