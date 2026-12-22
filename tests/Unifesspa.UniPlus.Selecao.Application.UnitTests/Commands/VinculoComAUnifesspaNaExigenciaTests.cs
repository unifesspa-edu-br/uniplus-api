namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDosDocumentosExigidos;

/// <summary>
/// A condição da exigência de documento cita o vínculo ativo de graduação, que vem do SIGAA e a pessoa não
/// responde: vale na fase em que o dado fica conhecido, e não antes dela.
/// </summary>
public sealed class VinculoComAUnifesspaNaExigenciaTests
{
    [Fact(DisplayName = "A exigência da habilitação cita o vínculo ativo, que o processo não pergunta")]
    public async Task Handle_ExigenciaDaHabilitacao_Aceita()
    {
        (ProcessoSeletivo processo, Mocks mocks, Guid tipoId) = ProcessoComAmplaConcorrencia(Fase(1, "INSCRICAO"), Fase(2, "HABILITACAO"));

        Result resultado = await DefinirAsync(processo, mocks, tipoId, "HABILITACAO");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.DadosColetados.Should().NotContain(static dado => dado.DadoCodigo == VinculoComAUnifesspaDeTeste.Codigo);
        processo.DocumentosExigidos.Should().ContainSingle()
            .Which.Condicoes.Should().ContainSingle().Which.Dado.Should().Be(VinculoComAUnifesspaDeTeste.Codigo);
    }

    [Fact(DisplayName = "A exigência da inscrição não cita o vínculo ativo, que só fica conhecido na habilitação")]
    public async Task Handle_ExigenciaDaInscricao_Recusa()
    {
        (ProcessoSeletivo processo, Mocks mocks, Guid tipoId) = ProcessoComAmplaConcorrencia(Fase(1, "INSCRICAO"), Fase(2, "HABILITACAO"));
        processo.RemoverFormulario(CodigoDoFormulario.Criar(CodigoDoFormularioDaExigencia).Value!, FormularioDeTeste.CatalogoDeTeste)
            .IsSuccess.Should().BeTrue();
        DeclararOFormularioDaExigencia(processo, processo.CronogramaFases.Single(static f => f.Codigo == "INSCRICAO").Id);

        Result resultado = await DefinirAsync(processo, mocks, tipoId, "INSCRICAO");

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.DadoConhecidoEmFasePosterior");
        processo.DocumentosExigidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem a fase de habilitação no cronograma, o vínculo ativo não é citado")]
    public async Task Handle_ProcessoSemHabilitacao_Recusa()
    {
        (ProcessoSeletivo processo, Mocks mocks, Guid tipoId) = ProcessoComAmplaConcorrencia(Fase(1, "INSCRICAO"));

        Result resultado = await DefinirAsync(processo, mocks, tipoId, "INSCRICAO");

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.FaseDoDadoForaDoCronograma");
    }

    private static async Task<Result> DefinirAsync(ProcessoSeletivo processo, Mocks mocks, Guid tipoId, string fase)
    {
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([VinculoComAUnifesspaDeTeste.Dado]));
        ItemDocumentoExigidoDeTeste item = GeralNoFormularioDaExigencia(processo.CronogramaFases.Single(f => f.Codigo == fase).Id, tipoId)
            .Condicional(new CondicaoGatilhoInput(0, VinculoComAUnifesspaDeTeste.Codigo, "IGUAL", "true"));
        return await HandleAsync(mocks, new(processo.Id, [RegraDeComprovacaoDeTeste.DeDocumento(item).Construir()]));
    }

    private static FaseCronograma Fase(int ordem, string codigo) => FaseCronograma.Criar(
        Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar($"fase_{ordem}").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: codigo == "INSCRICAO", coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(ordem, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;
}
