namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FaseDaRetificacaoDeTeste;

public sealed class ConferenciaDasBancasEmFaseIniciadaTests
{
    [Theory]
    [InlineData("criterioDeAtribuicaoDoRecurso")]
    [InlineData("presidenciaPodeRedesignarAnalise")]
    [InlineData("presidenciaPodeRedesignarRecurso")]
    [InlineData("bancaQueJulgaORecurso")]
    public void Conferir_DeclaracaoDoRecursoConformeAndamento_ProtegeFaseIniciada(string campo)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        AlteracoesDoDocumento.Alteracao alteracao = new("/cronograma/fases", fase.Chave.Valor,
            $"bancasRequeridas/banca/{campo}", "/recurso", TipoDaAlteracao.CampoAlterado);
        Conferir(fase, etapa, false, alteracao).Should().BeEmpty();
        Conferir(fase, etapa, true, alteracao).Single().Error.Code.Should().Be(RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        (fase, etapa) = Base(-1);
        alteracao = alteracao with { Chave = fase.Chave.Valor };
        Conferir(fase, etapa, true, alteracao).Single().Error.Code.Should().Be(RetificacaoErrorCodes.FaseConcluidaAlterada);
    }

    [Fact]
    public void Conferir_DuasDeclaracoesIndependentesEmFaseIniciada_AcumulaRecusas()
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        AlteracoesDoDocumento.Alteracao recurso = new("/cronograma/fases", fase.Chave.Valor,
            "bancasRequeridas/banca/bancaQueJulgaORecurso", "/recurso", TipoDaAlteracao.CampoAlterado);
        AlteracoesDoDocumento.Alteracao impedimento = AlteracaoDeImpedimento(fase, etapa, false);
        Conferir(fase, etapa, true, recurso, impedimento).Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("/recurso", RetificacaoErrorCodes.FaseEmAndamentoAlterada),
            ("/impedimento", RetificacaoErrorCodes.FaseEmAndamentoAlterada));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ImpedimentoEmFaseNaoIniciada_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        Conferir(fase, etapa, false, AlteracaoDeImpedimento(fase, etapa, naEtapa)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(false, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    [InlineData(true, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(true, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    public void Conferir_ImpedimentoEmFaseIniciada_RecusaComMensagemDoImpedimento(bool naEtapa, int fim, string codigo)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(fim);
        FieldError recusa = Conferir(fase, etapa, true, AlteracaoDeImpedimento(fase, etapa, naEtapa)).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/impedimento");
        recusa.Error.Code.Should().Be(codigo);
        recusa.Error.Message.Should().Contain("a declaração de impedimento de quem avaliou na banca não muda");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_FaseNaoIniciada_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        Conferir(fase, etapa, false, Alteracao(fase, etapa, naEtapa, "banca", "/primeiro")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(false, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    [InlineData(true, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(true, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    public void Conferir_FaseIniciada_RecusaUmaVezPorPonteiro(bool naEtapa, int fim, string codigo)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(fim);
        AlteracoesDoDocumento.Alteracao primeira = Alteracao(fase, etapa, naEtapa, "banca", "/primeiro");
        AlteracoesDoDocumento.Alteracao segunda = Alteracao(fase, etapa, naEtapa, "banca", "/segundo");
        Conferir(fase, etapa, true, primeira, primeira, segunda).Select(static recusa => (recusa.Field, recusa.Error.Code))
            .Should().Equal(("/primeiro", codigo), ("/segundo", codigo));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ItensEmFaseNaoIniciada_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        Conferir(fase, etapa, false, AlteracaoDeItens(fase, etapa, naEtapa)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(false, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    [InlineData(true, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(true, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    public void Conferir_ItensEmFaseIniciada_RecusaComMensagemDosItens(bool naEtapa, int fim, string codigo)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(fim);
        FieldError recusa = Conferir(fase, etapa, true, AlteracaoDeItens(fase, etapa, naEtapa)).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/itens");
        recusa.Error.Code.Should().Be(codigo);
        recusa.Error.Message.Should().Contain("os itens de conferência da banca não mudam");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_BancaInexistenteNaBase_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(-1);
        Conferir(fase, etapa, true, Alteracao(fase, etapa, naEtapa, "ausente", "/primeiro")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ResponsavelDoProdutoEmFaseNaoIniciada_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        Conferir(fase, etapa, false, AlteracaoDoProduto(fase, etapa, naEtapa, "/produto")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(false, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    [InlineData(true, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(true, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    public void Conferir_ResponsavelDoProdutoEmFaseIniciada_Recusa(bool naEtapa, int fim, string codigo)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(fim);
        FieldError recusa = Conferir(fase, etapa, true, AlteracaoDoProduto(fase, etapa, naEtapa, "/produto")).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/produto");
        recusa.Error.Code.Should().Be(codigo);
        recusa.Error.Message.Should().Be($"A fase {fase.Citacao} já começou, e a banca responsável pelo resultado não muda.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ResponsavelDoProdutoEmLugarAusente_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(-1);
        AlteracoesDoDocumento.Alteracao alteracao = AlteracaoDoProduto(fase, etapa, naEtapa, "/produto") with { Chave = "ausente" };
        Conferir(fase, etapa, true, alteracao).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_MudancasDeBancaEProduto_PreservaOrdemDoEnvio(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        AlteracoesDoDocumento.Alteracao produto = AlteracaoDoProduto(fase, etapa, naEtapa, "/produto");
        AlteracoesDoDocumento.Alteracao banca = Alteracao(fase, etapa, naEtapa, "banca", "/banca");
        Conferir(fase, etapa, true, produto, banca, produto).Select(static recusa => recusa.Field)
            .Should().Equal("/produto", "/banca");
        Conferir(fase, etapa, true, banca, produto).Select(static recusa => recusa.Field)
            .Should().Equal("/banca", "/produto");
    }

    [Theory]
    [InlineData(false, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(false, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    [InlineData(true, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(true, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    public void Conferir_ModalidadesEmFaseIniciada_RecusaUmaVezPorBanca(bool naEtapa, int fim, string codigo)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(fim);
        AlteracoesDoDocumento.Alteracao primeira = AlteracaoDeModalidades(fase, etapa, naEtapa, 0);
        AlteracoesDoDocumento.Alteracao segunda = AlteracaoDeModalidades(fase, etapa, naEtapa, 1);
        FieldError recusa = Conferir(fase, etapa, true, primeira, segunda).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/banca/modalidadesDaConvocacao");
        recusa.Error.Code.Should().Be(codigo);
        recusa.Error.Message.Should().Contain("as modalidades da convocação atendidas pela banca não mudam");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ModalidadesEmFaseNaoIniciada_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa) = Base(1);
        Conferir(fase, etapa, false, AlteracaoDeModalidades(fase, etapa, naEtapa, 0)).Should().BeEmpty();
    }

    private static AlteracoesDoDocumento.Alteracao AlteracaoDeModalidades(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa, int posicao) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? etapa.Chave.Valor : fase.Chave.Valor,
            $"{(naEtapa ? "bancas" : "bancasRequeridas")}/banca/modalidadesDaConvocacao/{posicao}",
            $"/banca/modalidadesDaConvocacao/{posicao}", TipoDaAlteracao.CampoAlterado);

    private static (FaseCronograma, EtapaProcesso) Base(int fim)
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-10), Instante.AddDays(fim)));
        fase.IncluirBancas([BancaRequerida.Criar(ChaveDe("banca"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), [], BancasDeTeste.Regra())]);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "entrevista", 1m, fase.Codigo);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveDe("banca"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra())]);
        return (fase, etapa);
    }

    private static AlteracoesDoDocumento.Alteracao Alteracao(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa, string banca, string ponteiro) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? etapa.Chave.Valor : fase.Chave.Valor,
            $"{(naEtapa ? "bancas" : "bancasRequeridas")}/{banca}/regraDeDeliberacao/modo", ponteiro, TipoDaAlteracao.CampoAlterado);

    private static AlteracoesDoDocumento.Alteracao AlteracaoDoProduto(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa, string ponteiro) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? etapa.Chave.Valor : fase.Chave.Valor,
            "publicacoesPrevistas/0/bancaResponsavelChave", ponteiro, TipoDaAlteracao.CampoAlterado);

    private static AlteracoesDoDocumento.Alteracao AlteracaoDeItens(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? etapa.Chave.Valor : fase.Chave.Valor,
            $"{(naEtapa ? "bancas" : "bancasRequeridas")}/banca/itensDeConferencia", "/itens", TipoDaAlteracao.ParteIncluida);

    private static AlteracoesDoDocumento.Alteracao AlteracaoDeImpedimento(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? etapa.Chave.Valor : fase.Chave.Valor,
            $"{(naEtapa ? "bancas" : "bancasRequeridas")}/banca/impedeQuemAvaliouDeJulgarORecurso", "/impedimento", TipoDaAlteracao.CampoAlterado);

    private static IReadOnlyList<FieldError> Conferir(FaseCronograma fase, EtapaProcesso etapa, bool iniciada, params AlteracoesDoDocumento.Alteracao[] alteracoes) =>
        ConferenciaDasBancasEmFaseIniciada.Conferir(new(alteracoes), new([fase], [etapa], Dados(iniciada ? Iniciadas(fase) : Iniciadas())));
}
