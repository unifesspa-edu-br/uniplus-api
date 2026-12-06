namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class GravacaoDiretaComDadoCalculadoTests
{
    private const string Modalidade = "MODALIDADE_CONVOCACAO";

    [Fact]
    public void DefinirFormulario_HabilitacaoAposResultadoComPaginaQueCitaModalidade_Aceita()
    {
        (ProcessoSeletivo processo, FaseCronograma habilitacao) = Cenario();

        Result resultado = processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id), null, PaginasComModalidade(), null, new(null, null), Catalogo(), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (PaginasComModalidade()).Select(static pagina => pagina.Codigo)]));

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Error.Code}: {e.Error.Message}")));
    }

    [Fact]
    public void DefinirDadosColetados_HabilitacaoAposResultadoComItemQueCitaModalidade_Aceita()
    {
        (ProcessoSeletivo processo, FaseCronograma habilitacao) = Cenario();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao))
            .IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), [Opcional("CERTIFICADO", 0, ExibicaoDeTeste.Quando(Modalidade, Operador.Igual, "AC"))], Catalogo());

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Error.Code}: {e.Error.Message}")));
    }

    private static CatalogoDosDadosCitados Catalogo() =>
        new(new Dictionary<string, string> { [Modalidade] = "RESULTADO_FINAL" }, [], new Dictionary<string, IReadOnlyCollection<string>>()) { DadosCalculados = [Modalidade] };

    private static IReadOnlyList<PaginaDoFormulario> PaginasComModalidade() =>
    [
        FormularioDeTeste.Paginas()[0],
        PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 1, TipoPaginaFormulario.Secao, null), "Dados", null, null,
            PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(Modalidade, Operador.Igual, JsonSerializer.SerializeToElement("AC")).Value!)]).Value!).Value!,
        FormularioDeTeste.Paginas()[^1],
    ];

    private static (ProcessoSeletivo Processo, FaseCronograma Habilitacao) Cenario()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS Modelo", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FaseCronograma resultado = FaseCronograma.Criar(ChaveLocal.Criar("resultado").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao, false, false, false, false),
            new DecisoesDeCronogramaDaFase(2, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), []).Value!;
        FaseCronograma habilitacao = FaseOrganizadaEmChamadasDeTeste.Criar(3, "HABILITACAO", "chamadas");
        processo.DefinirCronogramaFases([inscricao, resultado, habilitacao], []).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        return (processo, habilitacao);
    }
}
