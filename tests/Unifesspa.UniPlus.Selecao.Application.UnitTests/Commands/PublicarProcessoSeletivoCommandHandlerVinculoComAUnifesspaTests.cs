namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class PublicarProcessoSeletivoCommandHandlerTests
{
    [Fact(DisplayName = "A publicação guarda de onde vem o vínculo ativo de graduação que a condição da exigência cita")]
    public async Task Handle_ExigenciaPeloVinculoAtivo_GuardaAOrigemDoDado()
    {
        ProcessoSeletivo processo = ProcessoComExigenciaPeloVinculo();
        EntradaCanonicalizacao? entrada = null;
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo, e => entrada = e);
        CatalogoComOVinculo(mocks, VinculoComAUnifesspaDeTeste.Dado);

        (Result resposta, _) = await HandleAsync(mocks, processo, documento);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        MetadadoDadoCongelado dado = entrada!.DadosDeCatalogo.MetadadosDadosCongelados![VinculoComAUnifesspaDeTeste.Codigo];
        dado.Origem.Should().Be(OrigemDado.Integracao);
        dado.PontoResolucao.Should().Be("HABILITACAO");
    }

    [Fact(DisplayName = "Sem a proteção do vínculo ativo aprovada, a publicação é recusada e diz quem aprova")]
    public async Task Handle_VinculoAtivoSemProtecaoAprovada_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComExigenciaPeloVinculo();
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        CatalogoComOVinculo(mocks, VinculoComAUnifesspaDeTeste.Dado with { ProtecaoAprovada = false });

        (Result resposta, IEnumerable<object> eventos) = await HandleAsync(mocks, processo, documento);

        FieldError recusa = resposta.Errors.Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be("ProcessoSeletivo.DadoComProtecaoPendente");
        recusa.Error.Message.Should().StartWith(
            "O dado do candidato 'Vínculo ativo de graduação na Unifesspa', usado pelo processo, aguarda a aprovação do Representante do controlador");
        eventos.Should().BeEmpty();
        mocks.Canonicalizer.DidNotReceiveWithAnyArgs().Canonicalizar(default!);
    }

    private static ProcessoSeletivo ProcessoComExigenciaPeloVinculo()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out _);
        VinculoComAUnifesspaDeTeste.AcrescentarHabilitacao(processo);
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo()
            .NaFase(processo.CronogramaFases.Single(static f => f.Codigo == VinculoComAUnifesspaDeTeste.Fase).Id)
            .NoFormulario(CodigoDoFormulario.Criar(VinculoComAUnifesspaDeTeste.Formulario).Value!)
            .ComTipoDeOrigem(CadastrosVivos.IdentidadeDe("LAUDO_MEDICO"))
            .ComTipo("DECLARACAO", "Declaração", "PESSOAL")
            .Condicional([CondicaoGatilho.Criar(0, VinculoComAUnifesspaDeTeste.Codigo, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!])
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Norma institucional", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!])
            .Criar().Value!;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static void CatalogoComOVinculo(Mocks mocks, DadoCandidatoView vinculo) =>
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com([DadoModalidade() with { PontoResolucao = "RESULTADO_FINAL" }, vinculo]));
}
