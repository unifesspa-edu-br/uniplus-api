namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class TiposDeDeficienciaNaInscricaoTests(InscricaoDbFixture fixture)
{
    private const string Dado = "TIPO_DEFICIENCIA";
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Envio_DoisTipos_GravaELeNaMesmaOrdem()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_DoisTipos_GravaELeNaMesmaOrdem));
        (Guid id, _) = await PublicarEDivulgarAsync(db, processo, Valores());
        string etag = await _cenario.IniciarComoFernandaAsync(db, id);
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, id, Pedido(processo, "DEFICIENCIA_VISUAL", "TEA"), etag, "00000910");
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message);
        (Inscricao inscricao, _) = await _cenario.RelerAsync(id);
        inscricao.Formulario.Preenchimento.Respostas[Dado].EnumerateArray().Select(static v => v.GetString()).Should().Equal("DEFICIENCIA_VISUAL", "TEA");
    }

    [Fact]
    public async Task Envio_ObrigatorioSemTipo_RecusaUmaVezApontandoOCampo()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_ObrigatorioSemTipo_RecusaUmaVezApontandoOCampo));
        (Guid id, _) = await PublicarEDivulgarAsync(db, processo, Valores());
        string etag = await _cenario.IniciarComoFernandaAsync(db, id);
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, id, Pedido(processo), etag, "00000911");
        envio.IsSuccess.Should().BeFalse();
        envio.Errors.Where(static e => e.Field == Dado).Select(static e => e.Error.Code).Should().Equal(InscricaoErrorCodes.ItemObrigatorioAusente);
    }

    private static ProcessoSeletivo Processo(string nome)
    {
        Result<DadoColetado> campo = DadoColetadoDeTeste.Coletando(Dado, 2).DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("SENSIVEL").NaSecao(FormularioDeTeste.Secao).Criar();
        campo.IsSuccess.Should().BeTrue(campo.Error?.Message);
        return NovoProcessoDeInscricao(nome, camposAdicionais: [campo.Value!]);
    }

    private static Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> Valores() => new(StringComparer.Ordinal)
    {
        [Dado] = [new("DEFICIENCIA_VISUAL", "Deficiência visual", 0), new("TEA", "Transtorno do espectro autista", 1)],
    };

    private static InscricaoRequest Pedido(ProcessoSeletivo processo, params string[] tipos) =>
        PedidoDeEnvio(processo, new Dictionary<string, JsonElement> { [Dado] = JsonSerializer.SerializeToElement(tipos) });
}
