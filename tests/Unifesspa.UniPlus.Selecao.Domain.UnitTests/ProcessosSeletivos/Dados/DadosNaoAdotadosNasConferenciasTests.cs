namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

/// <summary>
/// O dado que o documento enviou numa parte que a leitura não adotou não é acusado de faltar no processo, mas o item do painel que o
/// confere fica pendente. O campo de grupo continua recusado onde nunca vale, e o dado que outro formulário produz é conferido por ele.
/// </summary>
public sealed class DadosNaoAdotadosNasConferenciasTests
{
    private const string Grupo = "FAMILIA";
    private const string FaseDeInscricao = "inscricao";
    private const string FaseRecusada = "recusada";

    private readonly FaseCronograma _inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
    private readonly FaseCronograma _resultado = FaseDeTeste.Criar(2, "RESULTADO");

    private static ColetaLida ComGrupoRecusadoEmFormularioAdotado(string? codigoDoGrupo = Grupo) =>
        Ler(new DeclaracoesDoDocumento(DocumentoLidoDeTeste.Identificacao(), Fases())
        {
            Formularios = [DoFormulario(0).ComGrupos(Grupo(0, codigoDoGrupo, 1, Item(0, RendaDoMembro, 1)) with { Minimo = "3", Maximo = "2" })],
            CalculosDosDados = [Calculo(0, BaixaRenda, Quando(0, RendaDoMembro, 1))],
        }, CadastrosDaColeta());

    private static ConfiguracaoDeclarada Configuracao(ColetaLida lida, string dadoComprovado)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComDados([dadoComprovado]).Criar().Value!;
        return original.ComExigencias(new([exigencia], original.Exigencias.RegrasDeComprovacao)).ComColeta(lida.Coleta).ComOrigem(lida.Origem);
    }

    [Fact(DisplayName = "A leitura registra o item, o campo de grupo e o cálculo que não adotou, e não o que adotou")]
    public void Leitura_RegistraSoOsDadosNaoAdotados()
    {
        ColetaLida lida = Ler(new DeclaracoesDoDocumento(DocumentoLidoDeTeste.Identificacao(), Fases())
        {
            Formularios =
            [
                DoFormulario(0).ComItens(Item(0, Renda, 1)),
                DoFormulario(1, "FAMILIA_DO_CANDIDATO", "ausente").ComItens(Item(0, Escolaridade, 1)).ComGrupos(Grupo(0, Grupo, 2, Item(0, RendaDoMembro, 1))),
            ],
            CalculosDosDados = [Calculo(0, BaixaRenda)],
        }, CadastrosDaColeta());

        new[] { Renda, Escolaridade, RendaDoMembro, BaixaRenda }.Select(dado => (lida.Origem.DadoEnviadoSemAdocao(dado), lida.Origem.GrupoDoDadoEnviadoSemAdocao(dado)))
            .Should().Equal((false, null), (true, null), (true, Grupo), (true, null));
    }

    [Theory(DisplayName = "O dado não adotado só deixa de contar para a inscrição quando o formulário é facultativo ou de fase adotada que não a coleta")]
    [InlineData(FaseDeInscricao, true, true)]
    [InlineData(FaseDeInscricao, null, true)]
    [InlineData(FaseDeInscricao, false, false)]
    [InlineData(FaseDeResultado, true, false)]
    [InlineData(FaseRecusada, true, true)]
    [InlineData(FaseRecusada, false, false)]
    [InlineData("ausente", true, true)]
    [InlineData(null, true, true)]
    public void Leitura_MarcaODadoQuePodeSerDaInscricao(string? fase, bool? obrigatorio, bool podeSer)
    {
        FaseNoDocumento[] fases = [.. Fases(), DocumentoLidoDeTeste.Fase(2, FaseRecusada, "TIPO_FORA_DO_CATALOGO")];
        ItemNoDocumento comErroProprio = Item(0, Renda, 1) with { Rotulo = null };
        FormularioNoDocumento formulario = (DoFormulario(0, fase: fase) with { Obrigatorio = obrigatorio })
            .ComItens(comErroProprio).ComGrupos(Grupo(0, Grupo, 2, Item(0, RendaDoMembro, 1)) with { Minimo = "3", Maximo = "2" });

        ColetaLida lida = ColetaLida.Ler(
            new DeclaracoesDoDocumento(DocumentoLidoDeTeste.Identificacao(), fases) { Formularios = [formulario] }, CadastrosDaColeta(),
            LeituraDasFases.Ler(fases, CadastrosComInscricao()));

        lida.Origem.ItemOuCalculoEnviadoSemAdocao(Renda).Should().BeTrue();
        lida.Origem.ItemOuCalculoDaInscricaoEnviadoSemAdocao(Renda).Should().Be(podeSer);
        lida.Origem.GrupoDoDadoEnviadoSemAdocao(RendaDoMembro).Should().Be(Grupo);
        lida.Origem.GrupoDoDadoDaInscricaoEnviadoSemAdocao(RendaDoMembro).Should().Be(podeSer ? Grupo : null);
    }

    private static CadastrosCitadosNoDocumento CadastrosComInscricao()
    {
        CadastrosCitadosNoDocumento cadastros = DocumentoLidoDeTeste.Cadastros();
        OrigemDoTipoDeFase inscricao = OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NaExecucao,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false);
        return new(cadastros.LidoEm)
        {
            Unidades = cadastros.Unidades,
            TiposFase = new Dictionary<string, OrigemDoTipoDeFase>(cadastros.TiposFase) { ["INSCRICAO"] = inscricao },
        };
    }

    [Theory(DisplayName = "O campo do grupo recusado em formulário adotado pode ser comprovado por documento, mas não citado por cálculo")]
    [InlineData(Grupo)]
    [InlineData(null)]
    public void GrupoRecusadoEmFormularioAdotado_RecusaSoOCalculo(string? codigoDoGrupo)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(ComGrupoRecusadoEmFormularioAdotado(codigoDoGrupo), RendaDoMembro);

        ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, CadastrosDeTeste.SemProtecaoVigente).Should().BeEmpty();
        PendenciasDosDados.RecusasDeDadosCitados(configuracao, null).Select(static recusa => (recusa.Field, recusa.Error.Code, recusa.Origem)).Should().Equal(
            ("coleta.calculosDosDados[0].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, RendaDoMembro));
    }

    [Theory(DisplayName = "O item do painel que confere o cálculo e o que confere o dado comprovado ficam pendentes sem o dado lido")]
    [InlineData("ausente", false)]
    [InlineData(FaseDeResultado, true)]
    public void Painel_CalculoEDocumentoComDadoNaoLido_FicamPendentes(string fase, bool cumprido)
    {
        ColetaLida lida = Ler(new DeclaracoesDoDocumento(DocumentoLidoDeTeste.Identificacao(), Fases())
        {
            Formularios = [DoFormulario(0, fase: fase).ComItens(Item(0, Renda, 1))],
            CalculosDosDados = [Calculo(0, BaixaRenda, Quando(0, Renda, 1))],
        }, CadastrosDaColeta());
        ConfiguracaoDeclarada configuracao = Configuracao(lida, Renda);
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Para(ProcessoConformeFactory.Criar());

        PendenciasDosDados.RecusasDeDadosCitados(configuracao, null).Should().BeEmpty();
        ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, CadastrosDeTeste.SemProtecaoVigente).Should().BeEmpty();
        ApoioConformidadePublicabilidadeEstrutural.Item(configuracao, cadastros, "derivacao_dados_citados_inexistentes").Ok.Should().Be(cumprido);
        ApoioConformidadePublicabilidadeEstrutural.Item(configuracao, cadastros, "exigencia_dado_comprovado_fora_do_processo").Ok.Should().Be(cumprido);
    }

    private ConhecimentoDosDados Conhecimento(DadoEnviadoSemAdocao? enviado, params ColetaDoFormulario[] coletas) =>
        new(coletas, CatalogoDosDadosCitados.Vazio with
        {
            DadosDeclarados = [Renda, Escolaridade],
            DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>> { [BaixaRenda] = [Renda], ["PERFIL"] = [Renda, Escolaridade] },
        }, [_inscricao, _resultado])
        {
            Origem = OrigemNoDocumento.DasPartesNaoAdotadas([], [], enviado is null ? [] : [enviado]),
        };

    [Theory(DisplayName = "O dado calculado só é desconhecido quando alguma dependência dele não foi enviada em parte nenhuma")]
    [InlineData(Renda, true, null)]
    [InlineData(BaixaRenda, true, null)]
    [InlineData("PERFIL", true, DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado)]
    [InlineData(BaixaRenda, false, DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado)]
    [InlineData(Renda, false, DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso)]
    public void NaExigencia_DadoOuDependenciaNaoAdotada_RecusaSoOQueNinguemEnviou(string dado, bool enviada, string? codigo)
    {
        ConhecimentoDosDados conhecimento = Conhecimento(enviada ? new(Renda, null, true) : null);

        ConhecimentoNaExigencia conhecido = conhecimento.NaExigencia(dado, new PontoDeUso(_inscricao, null));
        string? recusa = conhecido.Recusa?.Code;

        recusa.Should().Be(codigo);
        conhecido.Conhecido.Should().Be(codigo is null);
        conhecimento.DependeDeDadoNaoLido(dado).Should().Be(enviada);
    }

    [Theory(DisplayName = "A fase do catálogo que falta no cronograma só recusa o dado não lido quando a leitura não recusou fase nenhuma")]
    [InlineData(Renda, true)]
    [InlineData(Renda, false)]
    [InlineData(BaixaRenda, true)]
    [InlineData(BaixaRenda, false)]
    public void FaseDoCatalogoForaDoCronograma_DadoNaoLido_RecusaSoSemFaseRecusada(string dado, bool faseRecusada)
    {
        ConhecimentoDosDados conhecimento = Conhecimento(new(Renda, null, true));
        conhecimento = conhecimento with { Catalogo = conhecimento.Catalogo with { FaseDoCatalogoPorDado = new Dictionary<string, string> { [dado] = "HABILITACAO" } } };
        if (faseRecusada)
        {
            conhecimento = ComFaseRecusada(conhecimento);
        }

        PontoDeUso ponto = new(_inscricao, null);

        string? recusa = conhecimento.NaExigencia(dado, ponto).RecusaDaFase?.Code;
        recusa.Should().Be(faseRecusada ? null : ProcessoSeletivoErrorCodes.FaseDoDadoForaDoCronograma);
        conhecimento.NaExigencia(dado, ponto).Conhecido.Should().Be(faseRecusada);
        conhecimento.NoPonto(dado, ponto).Should().Be(faseRecusada ? ConhecimentoDoDadoNoPonto.Conhecido : ConhecimentoDoDadoNoPonto.FaseDoCatalogoForaDoCronograma);
    }

    [Theory(DisplayName = "O dado lido que o catálogo situa em fase fora do cronograma continua recusado, mesmo com uma fase recusada")]
    [InlineData(Renda, true)]
    [InlineData(Renda, false)]
    [InlineData(BaixaRenda, true)]
    [InlineData(BaixaRenda, false)]
    public void FaseDoCatalogoForaDoCronograma_DadoLido_ContinuaRecusado(string dado, bool faseRecusada)
    {
        ConhecimentoDosDados conhecimento = Conhecimento(null, ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), Renda));
        conhecimento = conhecimento with { Catalogo = conhecimento.Catalogo with { FaseDoCatalogoPorDado = new Dictionary<string, string> { [dado] = "HABILITACAO" } } };
        conhecimento = faseRecusada ? ComFaseRecusada(conhecimento) : conhecimento;
        PontoDeUso ponto = new(_inscricao, null);

        conhecimento.NaExigencia(dado, ponto).RecusaDaFase!.Code.Should().Be(ProcessoSeletivoErrorCodes.FaseDoDadoForaDoCronograma);
        conhecimento.NaExigencia(dado, ponto).Conhecido.Should().BeFalse();
    }

    private static ConhecimentoDosDados ComFaseRecusada(ConhecimentoDosDados conhecimento)
    {
        ParteRecusada fase = new("fases", "habilitacao", 2, new FieldError("/cronograma/fases/2/tipoFaseCodigo", new DomainError("teste", "recusa")));
        return conhecimento with { Origem = OrigemNoDocumento.Reunir([conhecimento.Origem, new OrigemNoDocumento(new Dictionary<string, IReadOnlyList<int>>(), [fase])]) };
    }

    [Fact(DisplayName = "O dado que um formulário aceito de fase posterior também pede continua recusado e não deixa o painel sem conferência")]
    public void NaExigencia_DadoTambemEmFormularioAceitoDeFasePosterior_ContinuaRecusado()
    {
        ConhecimentoDosDados conhecimento = Conhecimento(new(Renda, Grupo, true), ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("POSTERIOR", _resultado), Renda));

        conhecimento.RecusaDaFaseNaExigencia(Renda, new PontoDeUso(_inscricao, null))!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
        conhecimento.NaExigencia(Renda, new PontoDeUso(_inscricao, null)).Recusa!.Code.Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
        conhecimento.GrupoDoCampo(Renda).Should().BeNull();
        conhecimento.DependeDeDadoNaoLido(Renda).Should().BeFalse();
    }

    [Theory(DisplayName = "A regra de outro formulário só é recusada pelo dado que ninguém enviou ou pelo campo de grupo fora do grupo")]
    [InlineData(true, null, null)]
    [InlineData(true, Grupo, GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo)]
    [InlineData(false, null, GrafoFormularioErrorCodes.CitaDadoNaoConhecido)]
    public void RegraDeOutroFormulario_CitaDadoNaoAdotado_RecusaSoOQueNaoVale(bool enviado, string? grupo, string? codigo)
    {
        ColetaDoFormulario quemCita = (ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("COMPLEMENTO", _inscricao)) with
        { Itens = [new ItemDoGrafo(Escolaridade, 1, null, [Renda])] }).ComAsRegrasDoGrafo();
        ConhecimentoDosDados conhecimento = Conhecimento(enviado ? new(Renda, grupo, true) : null, quemCita);

        ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Select(static recusa => recusa.Error.Code).Should().Equal(codigo is null ? [] : [codigo]);
        ConferenciaDasRegrasDosFormularios.AlgumaCitaDadoNaoLido(conhecimento).Should().Be(enviado);
    }
}
