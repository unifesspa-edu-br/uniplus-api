namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class BancasMantidasAplicadasNaRetificacaoTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(true, false)]
    [InlineData(true, null)]
    public void AplicarDocumentoDaRetificacao_ImpedimentoDaFase_PreservaAsDemaisDeclaracoes(bool? anterior, bool? novo)
    {
        (ProcessoSeletivo processo, BancaRequerida banca, _) = ProcessoComBancas();
        BancaRequerida outra = BancaRequerida.Criar(Chave("outra"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [], BancasDeTeste.Regra());
        processo.CronogramaFases[0].IncluirBancas([outra]);
        Preparar(banca, anterior);
        outra.DeclararImpedimentoDeQuemAvaliou(false);
        Aplicar(processo, null);
        IdentidadeDaBanca identidade = PrepararIdentidade(processo, banca.Chave);
        object dados = DadosDaFase(banca, identidade);
        Aplicar(processo, Impedimentos(processo, false, banca.Chave, novo));
        banca.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(novo);
        outra.ImpedeQuemAvaliouDeJulgarORecurso.Should().BeFalse();
        DadosDaFase(banca, processo.IdentidadesDasBancas.Single(item => item.Id == identidade.Id)).Should().BeEquivalentTo(dados);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(true, false)]
    [InlineData(true, null)]
    public void AplicarDocumentoDaRetificacao_ImpedimentoDaEtapa_PreservaAsDemaisDeclaracoes(bool? anterior, bool? novo)
    {
        (ProcessoSeletivo processo, _, BancaDaEtapa banca) = ProcessoComBancas();
        BancaDaEtapa outra = BancaDaEtapa.Criar(Chave("outra"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), BancasDeTeste.Regra());
        processo.Etapas[0].IncluirBancas([outra]);
        Preparar(banca, anterior);
        outra.DeclararImpedimentoDeQuemAvaliou(false);
        Aplicar(processo, null);
        IdentidadeDaBanca identidade = PrepararIdentidade(processo, banca.Chave);
        object dados = DadosDaEtapa(banca, identidade);
        Aplicar(processo, Impedimentos(processo, true, banca.Chave, novo));
        banca.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(novo);
        outra.ImpedeQuemAvaliouDeJulgarORecurso.Should().BeFalse();
        DadosDaEtapa(banca, processo.IdentidadesDasBancas.Single(item => item.Id == identidade.Id)).Should().BeEquivalentTo(dados);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemBancasMantidas_PreservaOsImpedimentos()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        fase.DeclararImpedimentoDeQuemAvaliou(true);
        etapa.DeclararImpedimentoDeQuemAvaliou(false);
        Aplicar(processo, null);
        fase.ImpedeQuemAvaliouDeJulgarORecurso.Should().BeTrue();
        etapa.ImpedeQuemAvaliouDeJulgarORecurso.Should().BeFalse();
    }

    private static void Preparar(BancaRequerida banca, bool? impedimento)
    {
        banca.DeclararImpedimentoDeQuemAvaliou(impedimento);
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "Banca").IsSuccess.Should().BeTrue();
        banca.DeclararSessaoELiberacao(Sessao(), Liberacao());
    }

    private static void Preparar(BancaDaEtapa banca, bool? impedimento)
    {
        banca.DeclararImpedimentoDeQuemAvaliou(impedimento);
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "Banca").IsSuccess.Should().BeTrue();
        banca.DeclararSessaoELiberacao(Sessao(), Liberacao());
    }

    private static IdentidadeDaBanca PrepararIdentidade(ProcessoSeletivo processo, ChaveLocal chave)
    {
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(banca => banca.Chave == chave);
        identidade.ConciliarDeclaracao(new(chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())],
            [ItemDeConferencia.Criar(Chave("item"), "Documento", 1)]));
        return identidade;
    }

    private static object DadosDaFase(BancaRequerida banca, IdentidadeDaBanca identidade) => new
    {
        Identificacao = (banca.Id, banca.Chave),
        banca.FaseCronogramaId,
        banca.PosicaoNoTipo,
        banca.Tipo,
        banca.RegraDeDeliberacao,
        banca.Distribuicao,
        banca.Sessao,
        banca.Liberacao,
        banca.ConsequenciaDaAusencia,
        Categorias = banca.CandidatosAtendidos.ToArray(),
        Identidade = identidade.Id,
        Itens = identidade.ItensDeConferencia.Select(item => (item.Id, item.Chave, item.Texto, item.Posicao)).ToArray(),
        Modalidades = identidade.ModalidadesDaConvocacao.Select(modalidade => modalidade.Codigo).ToArray(),
    };

    private static object DadosDaEtapa(BancaDaEtapa banca, IdentidadeDaBanca identidade) => new
    {
        banca.Id,
        banca.Chave,
        banca.EtapaProcessoId,
        banca.PosicaoNoTipo,
        banca.Tipo,
        banca.RegraDeDeliberacao,
        banca.Distribuicao,
        banca.Sessao,
        banca.Liberacao,
        banca.ConsequenciaDaAusencia,
        Identidade = identidade.Id,
        Itens = identidade.ItensDeConferencia.Select(item => (item.Id, item.Chave, item.Texto, item.Posicao)).ToArray(),
        Modalidades = identidade.ModalidadesDaConvocacao.Select(modalidade => modalidade.Codigo).ToArray(),
    };

    private static SessaoDaBanca? Sessao() => SessaoDaBanca.Criar("PRESENCIAL", "Sala 1", null, "Banca").Value;

    private static LiberacaoDaDeclaracaoDeParticipacao? Liberacao() =>
        LiberacaoDaDeclaracaoDeParticipacao.Criar(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero), "Banca").Value;

    private static BancasMantidasLidas Impedimentos(ProcessoSeletivo processo, bool naEtapa, ChaveLocal banca, bool? valor) => new(
        new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>>(), new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>>(), OrigemNoDocumento.Identidade)
    {
        Impedimentos = [new(naEtapa, naEtapa ? processo.Etapas[0].Chave.Valor : processo.CronogramaFases[0].Chave.Valor, banca, valor)],
    };

    [Fact]
    public void AplicarDocumentoDaRetificacao_RegrasDeFaseEEtapa_SubstituiAsRegras()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        RegraDeDeliberacao regraDaFase = BancasDeTeste.Regra(5, 4);
        RegraDeDeliberacao regraDaEtapa = BancasDeTeste.Regra(7, 4);
        Aplicar(processo, Bancas(processo, regraDaFase, regraDaEtapa));
        fase.RegraDeDeliberacao.Should().BeSameAs(regraDaFase);
        etapa.RegraDeDeliberacao.Should().BeSameAs(regraDaEtapa);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_RegrasNulas_RemoveAsRegras()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        Aplicar(processo, Bancas(processo, null, null));
        fase.RegraDeDeliberacao.Should().BeNull();
        etapa.RegraDeDeliberacao.Should().BeNull();
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_BancasNaoCitadasOuInexistentes_PreservaAsExistentes()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        RegraDeDeliberacao? regraDaFase = fase.RegraDeDeliberacao;
        RegraDeDeliberacao? regraDaEtapa = etapa.RegraDeDeliberacao;
        BancasMantidasLidas bancas = new(
            new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.CronogramaFases[0].Chave.Valor] = [new(Chave("ausente"), null)] },
            new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.Etapas[0].Chave.Valor] = [new(Chave("ausente"), null)] }, OrigemNoDocumento.Identidade);
        Aplicar(processo, bancas);
        fase.RegraDeDeliberacao.Should().BeSameAs(regraDaFase);
        etapa.RegraDeDeliberacao.Should().BeSameAs(regraDaEtapa);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemBancasMantidas_PreservaAsRegras()
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        RegraDeDeliberacao? regraDaFase = fase.RegraDeDeliberacao;
        RegraDeDeliberacao? regraDaEtapa = etapa.RegraDeDeliberacao;
        Aplicar(processo, null);
        fase.RegraDeDeliberacao.Should().BeSameAs(regraDaFase);
        etapa.RegraDeDeliberacao.Should().BeSameAs(regraDaEtapa);
    }

    private static (ProcessoSeletivo, BancaRequerida, BancaDaEtapa) ProcessoComBancas()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        BancaRequerida fase = BancaRequerida.Criar(Chave("fase"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), [], BancasDeTeste.Regra());
        BancaDaEtapa etapa = BancaDaEtapa.Criar(Chave("etapa"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra());
        processo.CronogramaFases[0].IncluirBancas([fase]);
        processo.Etapas[0].DefinirBancas([etapa]);
        return (processo, fase, etapa);
    }

    private static BancasMantidasLidas Bancas(ProcessoSeletivo processo, RegraDeDeliberacao? fase, RegraDeDeliberacao? etapa) => new(
        new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.CronogramaFases[0].Chave.Valor] = [new(Chave("fase"), fase)] },
        new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> { [processo.Etapas[0].Chave.Valor] = [new(Chave("etapa"), etapa)] }, OrigemNoDocumento.Identidade);

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value;

    private static void Aplicar(ProcessoSeletivo processo, BancasMantidasLidas? bancas) =>
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null) { BancasMantidas = bancas }).IsSuccess.Should().BeTrue();
}
