namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// O processo que nasce em memória do documento do rascunho: tem o identificador e a unidade da linha, a configuração lida e a
/// origem da primeira publicação no instante recebido; a unidade que o documento cita tem de ser a da linha, e a diferente é parte
/// recusada no campo da unidade, junto das demais causas. O serviço não trava nem lê o rascunho.
/// </summary>
public sealed class ConfiguracaoDoRascunhoAPublicarTests
{
    private const string PonteiroDaUnidade = "/identificacao/unidadeAdministradoraCodigo";

    private static readonly DateTimeOffset Agora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly CenarioDoRascunho _cenario = new();

    private ConfiguracaoDoRascunhoAPublicar Servico => new(_cenario.Leitura, _cenario.UnidadesDoDocumento);

    private static InstanteDoComando Instante() => new(Agora, new DateOnly(2026, 11, 28));

    private Task<Result<ConfiguracaoDoRascunho>> MontarAsync(RascunhoDeProcessoSeletivo rascunho) =>
        Servico.MontarAsync(rascunho, Instante(), CancellationToken.None);

    [Fact(DisplayName = "O processo nasce em memória com o identificador e a unidade da linha do rascunho")]
    public async Task Processo_NasceComOIdentificadorEAUnidadeDaLinha()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<ConfiguracaoDoRascunho> montada = await MontarAsync(rascunho);

        montada.IsSuccess.Should().BeTrue(montada.Error?.Message);
        montada.Value!.Processo.Id.Should().Be(rascunho.Id);
        montada.Value.Processo.UnidadeAdministradoraOrigemId.Should().Be(CenarioDoRascunho.Ceps.Id);
        montada.Value.Processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho);
        montada.Value.Processo.Identidade.Nome.Should().Be("Processo Seletivo de Exemplo");
    }

    [Fact(DisplayName = "A origem da publicação leva o instante recebido, a posição enviada do documento e os motivos lidos")]
    public async Task Origem_LevaOInstanteAPosicaoEnviadaEOsMotivos()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<ConfiguracaoDoRascunho> montada = await MontarAsync(rascunho);

        montada.Value!.Origem.Instante.Should().Be(Instante());
        montada.Value.Origem.PosicoesNoDocumento.Should().BeSameAs(montada.Value.Lida.Configuracao.Origem);
        montada.Value.Origem.Motivos.Should().BeEquivalentTo(montada.Value.Lida.MotivosEscolhidos);
    }

    [Fact(DisplayName = "A unidade do documento igual à da linha não acrescenta recusa")]
    public async Task UnidadeIgualADaLinha_NaoRecusa()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<ConfiguracaoDoRascunho> montada = await MontarAsync(rascunho);

        montada.Value!.Lida.Configuracao.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A unidade do documento diferente da linha é parte recusada no campo da unidade, sem citar o código escrito")]
    public async Task UnidadeDiferenteDaLinha_ERecusadaNoCampoDaUnidade()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, CenarioDoRascunho.DocumentoValido(CenarioDoRascunho.Cga.Codigo));

        Result<ConfiguracaoDoRascunho> montada = await MontarAsync(rascunho);

        montada.IsSuccess.Should().BeTrue();
        ParteRecusada recusada = montada.Value!.Origem.PosicoesNoDocumento.PartesRecusadas.Should().ContainSingle().Subject;
        recusada.Causa.Field.Should().Be(PonteiroDaUnidade);
        recusada.Causa.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.UnidadeAdministradoraNaoEncontrada);
        recusada.Causa.Error.Message.Should().NotContain(CenarioDoRascunho.Cga.Codigo);
    }

    [Fact(DisplayName = "A recusa da unidade soma-se às que a leitura já recusou, sem as esconder")]
    public async Task UnidadeDiferente_SomaAsRecusasDaLeitura()
    {
        string documento = """
            { "identificacao": { "nome": "Processo", "unidadeAdministradoraCodigo": "CGA", "tipoProcessoCodigo": "INEXISTENTE" } }
            """;
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);

        Result<ConfiguracaoDoRascunho> montada = await MontarAsync(rascunho);

        montada.Value!.Origem.PosicoesNoDocumento.PartesRecusadas.Select(static parte => parte.Causa.Field).Should().Equal(
            "/identificacao/tipoProcessoCodigo", PonteiroDaUnidade);
    }

    [Fact(DisplayName = "O documento sem unidade citada não ganha a recusa da unidade diferente: a ausência é causa da completude")]
    public async Task UnidadeAusenteNoDocumento_NaoGanhaARecusaDaDiferenca()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(
            CenarioDoRascunho.Ceps, """{ "identificacao": { "nome": "Processo" } }""");

        Result<ConfiguracaoDoRascunho> montada = await MontarAsync(rascunho);

        montada.Value!.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O serviço não trava nem lê o rascunho: recebe-o pronto e não toca no banco")]
    public async Task NaoTravaNemLeOBanco()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        _cenario.Rascunhos.ClearReceivedCalls();

        await MontarAsync(rascunho);

        _cenario.Rascunhos.ReceivedCalls().Should().BeEmpty();
        _cenario.Processos.ReceivedCalls().Should().BeEmpty();
        _cenario.UnitOfWork.ReceivedCalls().Should().BeEmpty();
    }
}
