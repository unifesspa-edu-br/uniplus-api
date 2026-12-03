namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.CenarioDeRetificacaoDeTeste;

/// <summary>
/// O dado de outro formulário só é citado quando o formulário dele o coletou em todas as versões publicadas
/// (UNI-REQ-0144), vale para quem cita o dado ou depende dele, e a regra mora num ponto só do conhecimento dos dados.
/// </summary>
public sealed class ConhecimentoDosDadosNasVersoesPublicadasTests
{
    [Fact(DisplayName = "A regra que cita dado de outro formulário devolve a falha de leitura do histórico")]
    public void Conferir_RegraDeOutroFormularioComHistoricoIlegivel_DevolveFalhaDaLeitura()
    {
        Cenario cenario = Publicado();
        cenario.Processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE", 0, Novo)])
            .IsSuccess.Should().BeTrue();
        DomainError falha = new("Teste.HistoricoIlegivel", "Não foi possível ler o histórico de teste.");
        ConhecimentoDosDados conhecimento = DoProcesso(cenario) with { Publicadas = HistoricoDasVersoesPublicadas.Ilegivel(falha) };

        FieldError recusa = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Should().ContainSingle().Which;
        recusa.Error.Code.Should().Be(falha.Code);
        recusa.Error.Message.Should().Be(falha.Message);
    }

    private static ConhecimentoDosDados Conhecimento(Cenario cenario, params ColetaDoFormulario[] coletas) =>
        new(coletas, CadastrosDeTeste.SemDadosNoCatalogo, cenario.Processo.CronogramaFases) { Publicadas = HistoricoDasVersoesPublicadas.Lido(cenario.Publicadas) };

    private static CodigoDoFormulario Codigo(PapelDoFormularioDeTeste papel) => FormularioDeTeste.CodigoDoPapel(papel);

    private static ConhecimentoDosDados DoProcesso(Cenario cenario) =>
        ConhecimentoDosDados.Da(cenario.Processo.Declaracao(), CadastrosDeTeste.ComOsDerivadosDoSistema) with { Publicadas = HistoricoDasVersoesPublicadas.Lido(cenario.Publicadas) };

    [Fact(DisplayName = "Antes da primeira publicação toda resposta é garantida")]
    public void SemVersoesPublicadas_NadaEhRecusado()
    {
        Cenario cenario = Publicado();

        (DoProcesso(cenario) with { Publicadas = HistoricoDasVersoesPublicadas.AntesDaPrimeiraPublicacao })
            .NaoGarantidoNasVersoesPublicadas(Novo, Codigo(PapelDoFormularioDeTeste.Habilitacao)).Should().BeNull();
    }

    [Fact(DisplayName = "O dado de outro formulário que as versões publicadas não garantem é devolvido com o formulário que o produz")]
    public void DadoDeOutroFormularioNaoGarantido_EDevolvido()
    {
        Cenario cenario = Publicado();

        (string Dado, CodigoDoFormulario Produtor)? naoGarantido =
            DoProcesso(cenario).NaoGarantidoNasVersoesPublicadas(Novo, Codigo(PapelDoFormularioDeTeste.Habilitacao));

        naoGarantido.Should().Be((Novo, Codigo(PapelDoFormularioDeTeste.Inscricao)));
    }

    [Fact(DisplayName = "O dado do próprio formulário de quem cita segue a versão dele e não é recusado")]
    public void DadoDoProprioFormulario_NaoEhRecusado()
    {
        Cenario cenario = Publicado();

        DoProcesso(cenario).NaoGarantidoNasVersoesPublicadas(Novo, Codigo(PapelDoFormularioDeTeste.Inscricao)).Should().BeNull();
    }

    [Fact(DisplayName = "O dado coletado em todas as versões publicadas é garantido")]
    public void DadoColetadoEmTodasAsVersoes_EhGarantido()
    {
        Cenario cenario = Publicado();

        DoProcesso(cenario).NaoGarantidoNasVersoesPublicadas("TEM_RENDA", Codigo(PapelDoFormularioDeTeste.Habilitacao)).Should().BeNull();
    }

    [Fact(DisplayName = "O formulário acrescentado depois da publicação garante o que produz")]
    public void FormularioAcrescentadoNaRetificacao_GaranteOQueProduz()
    {
        Cenario cenario = Publicado(comHabilitacao: false);
        cenario.Processo.DefinirFormulario(
                PapelDoFormularioDeTeste.Habilitacao, cenario.Habilitacao.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao))
            .IsSuccess.Should().BeTrue();
        cenario.Processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [Item("COMPROVANTE", 0)]).IsSuccess.Should().BeTrue();

        DoProcesso(cenario).NaoGarantidoNasVersoesPublicadas("COMPROVANTE", Codigo(PapelDoFormularioDeTeste.Inscricao)).Should().BeNull();
    }

    [Fact(DisplayName = "O dado com dois formulários produtores é garantido quando algum deles o garante")]
    public void DadoComDoisProdutores_BastaUmGarantir()
    {
        Cenario cenario = Publicado();
        FormularioDeclarado inscricao = new(Codigo(PapelDoFormularioDeTeste.Inscricao), cenario.Inscricao.Id, Obrigatorio: true);
        FormularioDeclarado habilitacao = new(Codigo(PapelDoFormularioDeTeste.Habilitacao), cenario.Habilitacao.Id, Obrigatorio: true);
        ConhecimentoDosDados conhecimento = Conhecimento(
            cenario, ColetaDeTeste.Coleta(inscricao, "TEM_RENDA", Novo), ColetaDeTeste.Coleta(habilitacao, "COMPROVANTE", Novo));
        CodigoDoFormulario quemCita = Codigo(PapelDoFormularioDeTeste.IsencaoTaxa);

        conhecimento.NaoGarantidoNasVersoesPublicadas("COMPROVANTE", quemCita).Should().BeNull();
        conhecimento.NaoGarantidoNasVersoesPublicadas(Novo, quemCita).Should().NotBeNull();
    }

    [Fact(DisplayName = "A dependência de derivado que as versões publicadas não garantem recusa o derivado")]
    public void DerivadoComDependenciaNaoGarantida_EhRecusado()
    {
        Cenario cenario = Publicado();
        cenario.Processo.DefinirRegrasDerivacao(Derivacoes(indireto: true, Novo)).IsSuccess.Should().BeTrue();

        DoProcesso(cenario).NaoGarantidoNasVersoesPublicadas("RENDA_DECLARADA", Codigo(PapelDoFormularioDeTeste.Habilitacao))
            .Should().Be((Novo, Codigo(PapelDoFormularioDeTeste.Inscricao)));
    }

    [Fact(DisplayName = "O ciclo de dependências termina sem recusa")]
    public void CicloDeDependencias_Termina()
    {
        Cenario cenario = Publicado();
        CatalogoDosDadosCitados ciclo = CadastrosDeTeste.SemDadosNoCatalogo with
        {
            DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>> { ["A"] = ["B"], ["B"] = ["A"] },
        };

        (DoProcesso(cenario) with { Catalogo = ciclo }).NaoGarantidoNasVersoesPublicadas("A", Codigo(PapelDoFormularioDeTeste.Habilitacao))
            .Should().BeNull();
    }
}
