namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.ProcessoComRecursoDeTeste;

public sealed class CadastrosComDefeitoBuilderTests
{
    private const string AtoDoResultado = "RESULTADO_CLASSIFICACAO";

    private static string[] Causas(ProcessoSeletivo processo, CadastrosDaConfiguracao cadastros) =>
        Codigos(processo, processo.Declaracao(), cadastros);

    private static string[] Acrescentadas(ProcessoSeletivo processo, Func<CadastrosComDefeitoBuilder, CadastrosComDefeitoBuilder> defeito) =>
        Acrescentados(
            Causas(processo, CadastrosComDefeitoBuilder.Para(processo).Montar()),
            Causas(processo, defeito(CadastrosComDefeitoBuilder.Para(processo)).Montar()));

    [Fact(DisplayName = "Os cadastros sem defeito deixam o processo conforme")]
    public void Montar_SemDefeito_ProcessoConforme()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        Causas(processo, CadastrosComDefeitoBuilder.Para(processo).Montar()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem calendário vigente, a conferência recusa a contagem dos prazos do recurso")]
    public void SemCalendarioVigente_ConferenciaRecusaOCalendarioAusente()
    {
        string[] acrescentadas = Acrescentadas(Criar(), static cadastros => cadastros.SemCalendarioVigente());

        acrescentadas.Should().Equal("ProcessoSeletivo.CalendarioVigenteAusente");
    }

    [Fact(DisplayName = "Sem a regra no catálogo, a conferência recusa a referência que não corresponde a ele")]
    public void SemARegra_ConferenciaRecusaAReferenciaDaRegra()
    {
        string codigo = RegraDeCalculoDaNota.ClassificacaoImportada.Codigo();

        string[] acrescentadas = Acrescentadas(ProcessoConformeFactory.Criar(), cadastros => cadastros.SemARegra(codigo));

        acrescentadas.Should().Equal("ProcessoSeletivo.RegraCitadaNaoCorrespondeAoCatalogo");
    }

    [Fact(DisplayName = "O tipo de ato único que o cronograma declara em dois produtos é recusado")]
    public void ComTipoDeAtoUnico_DeclaradoEmDoisProdutos_ConferenciaRecusaARepeticao()
    {
        string[] acrescentadas = Acrescentadas(Criar(), static cadastros => cadastros.ComTipoDeAtoUnico(AtoDoResultado));

        acrescentadas.Should().Equal("ProcessoSeletivo.TipoDeAtoUnicoDeclaradoMaisDeUmaVez");
    }

    [Fact(DisplayName = "O tipo que congela a configuração e é declarado como item de resultado é recusado em cada produto")]
    public void ComTipoQueCongelaDeclaradoComoResultado_ConferenciaRecusaOTipo()
    {
        string[] acrescentadas = Acrescentadas(ProcessoConformeFactory.Criar(), static cadastros => cadastros.ComTipoQueCongelaDeclaradoComoResultado(AtoDoResultado));

        acrescentadas.Should().Equal("ProcessoSeletivo.TipoQueCongelaDeclaradoComoResultado");
    }

    [Fact(DisplayName = "O tipo classificado como resultado e declarado sem papel é recusado")]
    public void ComAtoDeResultadoSemPapel_ConferenciaRecusaOProdutoSemPapel()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        FaseCronograma semPapel = new ModeloDeFase("RESULTADO_FINAL", 1) { OrigemData = OrigemDataFase.NoEdital }
            .Publicando(ProdutoDaFase.Criar(AtoDoResultado, papel: null)).Adotada();
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).TrocandoFase(semPapel.Codigo, semPapel).Montar();

        string[] semDefeito = Codigos(processo, lida, CadastrosComDefeitoBuilder.Para(processo).ComAtoSemClassificacaoDeResultado(AtoDoResultado).Montar());
        string[] comDefeito = Codigos(processo, lida, CadastrosComDefeitoBuilder.Para(processo).ComAtoDeResultadoSemPapel(AtoDoResultado).Montar());

        Acrescentados(semDefeito, comDefeito).Should().Equal("ProcessoSeletivo.ResultadoDeclaradoSemPapel");
    }

    [Fact(DisplayName = "Com um corretor só, a etapa que exige correção independente é recusada")]
    public void ComUmCorretor_EtapaDeCorrecaoIndependente_ConferenciaRecusaOMinimo()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        EtapaProcesso etapa = EtapaDeCorrecaoIndependenteDeTeste.Criar();
        ConferenciasDasBancasPorChave conferencias = new(etapa.Bancas.Select(static banca =>
            new ConferenciaDaBancaDeclarada(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], [])));
        processo.DefinirEtapas([.. processo.Etapas, etapa], conferencias).IsSuccess.Should().BeTrue();

        string[] sem = Causas(processo, CadastrosComDefeitoBuilder.Para(processo).Montar());
        string[] acrescentadas = Acrescentadas(processo, static cadastros => cadastros.ComUmCorretor());

        sem.Should().BeEmpty();
        acrescentadas.Should().Equal("EtapaProcesso.CorrecaoIndependenteComMenosDeDoisCorretores");
    }

    [Fact(DisplayName = "O motivo escolhido que o cadastro desativou é recusado na versão que nasce")]
    public void ComMotivoInativo_ConferenciaRecusaOMotivoDesativado()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();

        string[] acrescentadas = Acrescentadas(processo, static cadastros => cadastros.ComMotivoInativo(versaoQueNasce: 1));

        acrescentadas.Should().Equal("MotivoDeDecisao.MotivoDesativado");
    }
}
