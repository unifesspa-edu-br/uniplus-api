namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;
using System.Text.Json;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

/// <summary>Bancas do mesmo tipo e lugar usam conjuntos iguais ou sem modalidades em comum, e a cobertura é conferida quando as competências são conhecidas.</summary>
public sealed class CompetenciasDasBancasPorModalidadeTests
{
    private static readonly string[] Oferecidas = ["AC", "AC_PCD", "LI_EP"];

    private static ModalidadeDaConvocacaoCopiada Copia(string codigo) => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.NewGuid());

    private static (BancaDaEtapa Banca, string[]? Modalidades) Sem() => Criada(null);

    private static (BancaDaEtapa Banca, string[]? Modalidades) DaEtapa(params string[] modalidades) => Criada(modalidades);

    private static (BancaDaEtapa Banca, string[]? Modalidades) Criada(string[]? modalidades) => (
        BancaDaEtapa.Criar(
            ChaveLocal.Criar($"banca_{Guid.NewGuid():N}").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
            BancasDeTeste.Regra()), modalidades);

    private static IReadOnlyList<FieldError> Conferir(params (BancaDaEtapa Banca, string[]? Modalidades)[] bancas) =>
        ConferenciaDasCompetenciasDasBancas.Conferir(
            Fases(new ModeloDeFase("AVALIACAO", 1)), EtapaComPublico([.. bancas.Select(static item => item.Banca)]),
            new([]), new(bancas.Select(static item => new ConferenciaDaBancaDeclarada(
                item.Banca.Chave, item.Modalidades is null ? null : [.. item.Modalidades.Select(Copia)], []))), Oferecidas, Conhecimento(), new Dictionary<string, DadoDoCandidatoCitado>());

    private static EtapasDoProcesso EtapaComPublico(BancaDaEtapa[] bancas)
    {
        PredicadoDnf publico = PredicadoDnf.CriarDeCondicoesAgrupadas([.. Oferecidas.Select((codigo, indice) =>
            (indice, CondicaoDnf.Criar("MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement(codigo)).Value!))]).Value!;
        return new([(EtapaNaFase("AVALIACAO") with { Bancas = bancas }).Declarar() with { CondicaoDoPublico = publico }]);
    }

    private static ConhecimentoDosDados Conhecimento() => new([], new(new Dictionary<string, string>(), [],
        new Dictionary<string, IReadOnlyCollection<string>>()), [new ModeloDeFase("AVALIACAO", 1).Criar()]);

    [Fact(DisplayName = "Bancas sem declaração têm competência indeterminada e não geram causa")]
    public void SemFiltro_SemCausa() => Conferir(Sem(), Sem()).Should().BeEmpty();

    [Fact(DisplayName = "Bancas com o mesmo conjunto, em qualquer ordem, julgam em paralelo e cobrem as modalidades")]
    public void ConjuntosIguais_SemCausa() =>
        Conferir(DaEtapa("AC", "AC_PCD", "LI_EP"), DaEtapa("LI_EP", "AC", "AC_PCD")).Should().BeEmpty();

    [Fact(DisplayName = "Bancas com conjuntos disjuntos que cobrem todas as modalidades não geram causa")]
    public void ConjuntosDisjuntos_SemCausa() =>
        Conferir(DaEtapa("AC"), DaEtapa("AC_PCD", "LI_EP")).Should().BeEmpty();

    [Fact(DisplayName = "Conjuntos que se cruzam sem serem iguais são recusados na banca posterior, citando o que têm em comum")]
    public void ConjuntosCruzados_RecusaNaPosterior()
    {
        FieldError causa = Conferir(DaEtapa("AC", "AC_PCD"), DaEtapa("AC_PCD", "LI_EP")).Should().ContainSingle().Subject;

        causa.Field.Should().Be("etapas[0].bancas[1].modalidadesDaConvocacao");
        causa.Error.Code.Should().Be(BancaErrorCodes.CompetenciasSobrepostas);
        causa.Error.Message.Should().Contain("AC_PCD");
    }

    [Fact(DisplayName = "A banca sem declaração não prova sobreposição nem falta de cobertura")]
    public void AusenteEDeclarado_SemCausa() => Conferir(DaEtapa("AC"), Sem()).Should().BeEmpty();

    [Fact(DisplayName = "A banca indeterminada não esconde a sobreposição entre bancas conhecidas")]
    public void IndeterminadaEntreConhecidas_SobreposicaoRecusada()
    {
        FieldError causa = Conferir(DaEtapa("AC", "AC_PCD"), Sem(), DaEtapa("AC_PCD", "LI_EP")).Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be(BancaErrorCodes.CompetenciasSobrepostas);
    }

    [Fact(DisplayName = "A banca declarada vazia não atende nenhuma modalidade e não se sobrepõe a ninguém")]
    public void DeclaradoVazio_NaoSobrepoe() =>
        Conferir(DaEtapa("AC", "AC_PCD", "LI_EP"), DaEtapa()).Should().BeEmpty();

    [Fact(DisplayName = "Modalidade oferecida que nenhuma banca declarada atende é recusada, citando a modalidade")]
    public void ModalidadeSemBanca_Recusa()
    {
        FieldError causa = Conferir(DaEtapa("AC"), DaEtapa("AC_PCD")).Should().ContainSingle().Subject;

        causa.Error.Code.Should().Be(BancaErrorCodes.ModalidadeSemAtendimento);
        causa.Error.Message.Should().Contain("LI_EP");
    }

    [Fact(DisplayName = "A etapa sem nenhuma banca com filtro não tem cobertura conferida")]
    public void SemFiltroNoGrupo_SemCobertura() => Conferir(Sem()).Should().BeEmpty();

    [Fact(DisplayName = "A sobreposição e a falta de cobertura acumulam, as sobreposições primeiro")]
    public void SobreposicaoECobertura_Acumulam()
    {
        IReadOnlyList<FieldError> causas = Conferir(DaEtapa("AC", "AC_PCD"), DaEtapa("AC_PCD"));

        causas.Select(static causa => causa.Error.Code).Should().Equal(BancaErrorCodes.CompetenciasSobrepostas, BancaErrorCodes.ModalidadeSemAtendimento);
    }
    [Fact(DisplayName = "A conferência recusa uma montagem sem a chave da banca")]
    public void ChaveAusente_LancaExcecao()
    {
        BancaDaEtapa banca = Sem().Banca;
        Action conferir = () => ConferenciaDasCompetenciasDasBancas.Conferir(
            Fases(new ModeloDeFase("AVALIACAO", 1)), EtapaComPublico([banca]),
            new([]), new([]), Oferecidas, Conhecimento(), new Dictionary<string, DadoDoCandidatoCitado>());

        conferir.Should().Throw<KeyNotFoundException>();
    }

    [Fact(DisplayName = "A conferência usa as modalidades do índice em vez da declaração da banca")]
    public void ModalidadesDoIndice_DeterminamCobertura()
    {
        BancaDaEtapa banca = DaEtapa("AC", "AC_PCD", "LI_EP").Banca;
        ConferenciasDasBancasPorChave conferencias = new([new(banca.Chave, [], [])]);

        IReadOnlyList<FieldError> causas = ConferenciaDasCompetenciasDasBancas.Conferir(
            Fases(new ModeloDeFase("AVALIACAO", 1)), EtapaComPublico([banca]),
            new([]), conferencias, Oferecidas, Conhecimento(), new Dictionary<string, DadoDoCandidatoCitado>());

        causas.Select(static causa => causa.Error.Code).Should().Equal(Enumerable.Repeat(BancaErrorCodes.ModalidadeSemAtendimento, 3));
    }

    [Fact(DisplayName = "A chave repetida usa a primeira conferência sem recusa extra")]
    public void ChaveRepetida_UsaPrimeiraConferencia()
    {
        BancaDaEtapa banca = Sem().Banca;
        ConferenciasDasBancasPorChave conferencias = new([new(banca.Chave, null, []), new(banca.Chave, [], [])]);

        IReadOnlyList<FieldError> causas = ConferenciaDasCompetenciasDasBancas.Conferir(
            Fases(new ModeloDeFase("AVALIACAO", 1)), EtapaComPublico([banca, banca]),
            new([]), conferencias, Oferecidas, Conhecimento(), new Dictionary<string, DadoDoCandidatoCitado>());

        causas.Should().BeEmpty();
    }

}
