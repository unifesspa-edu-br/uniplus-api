namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AplicarDocumentoDaRetificacao_BancaSemFiltro_DeclaraModalidadesComCopia(bool naEtapa)
    {
        (ProcessoSeletivo processo, BancaRequerida fase, BancaDaEtapa etapa) = ProcessoComBancas();
        ChaveLocal chave = naEtapa ? etapa.Chave : fase.Chave;
        Aplicar(processo, null);
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(item => item.Chave == chave);
        Guid origem = Guid.NewGuid();
        ModalidadeDaConvocacaoCopiada modalidade = ModalidadeDaConvocacaoCopiada.Criar("AC", origem);
        Aplicar(processo, Modalidades(processo, naEtapa, chave, [modalidade]));
        identidade.FiltroDeModalidadesDeclarado.Should().BeTrue();
        identidade.ModalidadesDaConvocacao.Should().ContainSingle().Which.Should().Match<ModalidadeDaConvocacaoCopiada>(
            copia => copia.Codigo == "AC" && copia.OrigemId == origem && copia.Posicao == 1);
        identidade.Id.Should().Be(naEtapa ? etapa.Id : fase.Id);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AplicarDocumentoDaRetificacao_ItensOuModalidadesAlterados_PreservaAmbasAsDeclaracoes(bool alterarModalidades, bool alterarItens)
    {
        (ProcessoSeletivo processo, BancaRequerida banca, _) = ProcessoComBancas();
        Aplicar(processo, null);
        IdentidadeDaBanca identidade = PrepararIdentidade(processo, banca.Chave);
        BancasMantidasLidas lidas = Modalidades(processo, false, banca.Chave,
            alterarModalidades ? [ModalidadeDaConvocacaoCopiada.Criar("LB", Guid.NewGuid())] : null);
        if (!alterarModalidades) lidas = lidas with { Modalidades = [] };
        if (alterarItens) lidas = lidas with { Itens = ItensNovos(processo, banca) };
        Aplicar(processo, lidas);
        identidade.ModalidadesDaConvocacao.Select(item => item.Codigo).Should().Equal(alterarModalidades ? "LB" : "AC");
        identidade.ItensDeConferencia.Select(item => item.Texto).Should().Equal(alterarItens ? "Comprovante" : "Documento");
        identidade.FiltroDeModalidadesDeclarado.Should().BeTrue();
    }

    private static IReadOnlyList<ItensLidosDaBanca> ItensNovos(ProcessoSeletivo processo, BancaRequerida banca) =>
        [new(LugarDaBanca.Fase, processo.CronogramaFases[0].Chave.Valor, banca.Chave, [ItemDeConferencia.Criar(Chave("novo"), "Comprovante", 1)])];

    [Fact]
    public void AplicarDocumentoDaRetificacao_ModalidadesNulas_RemoveFiltroEPreservaItens()
    {
        (ProcessoSeletivo processo, BancaRequerida banca, _) = ProcessoComBancas();
        Aplicar(processo, null);
        IdentidadeDaBanca identidade = PrepararIdentidade(processo, banca.Chave);
        Aplicar(processo, Modalidades(processo, false, banca.Chave, null));
        identidade.FiltroDeModalidadesDeclarado.Should().BeFalse();
        identidade.ModalidadesDaConvocacao.Should().BeEmpty();
        identidade.ItensDeConferencia.Select(item => item.Texto).Should().Equal("Documento");
    }

    private static BancasMantidasLidas Modalidades(ProcessoSeletivo processo, bool naEtapa, ChaveLocal banca,
        IReadOnlyList<ModalidadeDaConvocacaoCopiada>? modalidades) => new(
            new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>>(), new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>>(), OrigemNoDocumento.Identidade)
        {
            Modalidades = [new(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, naEtapa ? processo.Etapas[0].Chave.Valor : processo.CronogramaFases[0].Chave.Valor, banca, modalidades)],
        };

    private static void Preparar(BancaRequerida banca, bool? impedimento)
    {
        banca.DeclararImpedimentoDeQuemAvaliou(impedimento);
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "PREFERIR_QUEM_AVALIOU", "Banca").IsSuccess.Should().BeTrue();
        banca.DeclararSessaoELiberacao(Sessao(), Liberacao());
    }

    private static void Preparar(BancaDaEtapa banca, bool? impedimento)
    {
        banca.DeclararImpedimentoDeQuemAvaliou(impedimento);
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "PREFERIR_QUEM_AVALIOU", "Banca").IsSuccess.Should().BeTrue();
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
        Impedimentos = [new(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, naEtapa ? processo.Etapas[0].Chave.Valor : processo.CronogramaFases[0].Chave.Valor, banca, valor)],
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
