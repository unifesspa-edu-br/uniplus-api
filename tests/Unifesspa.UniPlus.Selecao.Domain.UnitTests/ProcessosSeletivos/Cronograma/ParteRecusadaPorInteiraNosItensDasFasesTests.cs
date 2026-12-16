namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaPorInteiraNosItensDasFasesTests
{
    [Theory]
    [InlineData("cronograma_fases_em_conjunto")]
    [InlineData("cronograma_precedencia_entre_fases")]
    [InlineData("cronograma_ancora_do_recurso")]
    [InlineData("cronograma_candidatos_atendidos_das_bancas")]
    public void Item_FaseDeTipoInexistente_CitaPosicaoEFicaPendente(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));
        ItemConformidade item = Item(Configuracao(lidos), codigo);

        Cronograma(lidos).Fases.Should().HaveCount(2);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 3 da lista de fases do documento)");
    }

    [Theory]
    [InlineData("cronograma_fases_em_conjunto")]
    [InlineData("cronograma_precedencia_entre_fases")]
    [InlineData("cronograma_ancora_do_recurso")]
    [InlineData("cronograma_candidatos_atendidos_das_bancas")]
    public void Item_SemFaseRecusadaPorInteiro_MantemDecisaoETexto(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"));
        ItemConformidade item = Item(Configuracao(lidos), codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Theory]
    [InlineData("cronograma_fases_em_conjunto")]
    [InlineData("cronograma_precedencia_entre_fases")]
    [InlineData("cronograma_ancora_do_recurso")]
    [InlineData("cronograma_candidatos_atendidos_das_bancas")]
    public void Item_ParteDeFaseAceitaRecusada_NaoTrataComoFaseInteira(string codigo)
    {
        FaseCronograma fase = new ModeloDeFase("AVALIACAO", 1) { Nome = "Avaliação" }.Adotada();
        ItemConformidade item = Item(Lida([fase], [], ComPartesRecusadas("fases[0].unidadeResponsavel")), codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Precedencia_NaoLidaComFaseRecusada_ContinuaConforme()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Identificacao(), Fase(0, "primeira"), Fase(1, "segunda", "RECURSO"), Fase(2, "terceira", "INEXISTENTE"));
        ItemConformidade item = Cronograma(lidos).ItemDaPrecedenciaEntreFases(PrecedenciasDosCadastros.NaoLidas);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    private static ItemConformidade Item(ConfiguracaoDeclarada configuracao, string codigo) =>
        ItensDoCronograma.Avaliar(configuracao, CadastrosDeTeste.Padrao).Single(item => item.Codigo == codigo);
}
