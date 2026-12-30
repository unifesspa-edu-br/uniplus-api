namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

internal sealed class CenarioDosPrazosNoHost(InscricaoDbFixture fixture)
{
    private const string Complemento = "COMPLEMENTO_DA_INSCRICAO";
    private const string Campo = "CAMPO_DO_COMPLEMENTO";
    private readonly CenarioDeInscricaoPublicada _publicado = new(fixture);
    internal Guid InscricaoDoProcesso { get; private set; }
    internal CenarioDoEncerramentoDoPrazo Outro { get; private set; } = null!;
    internal Guid ProcessoComDoisFormularios { get; private set; }
    internal Guid ProcessoComUmFormulario { get; private set; }
    internal Guid[] PreenchimentosDoProcesso { get; private set; } = [];
    internal Guid PreenchimentoDoOutroProcesso { get; private set; }
    internal static DateTimeOffset Agora => CenarioDoEncerramentoDoPrazo.Fim.AddDays(1);

    internal async Task PrepararAsync()
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.ProcessoComFormulariosObrigatorios(nameof(CenarioDosPrazosNoHost), (Complemento, Campo));
        await using UniPlusDbContext db = fixture.CreateDbContext();
        (ProcessoComDoisFormularios, _) = await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo);
        string etag = await _publicado.IniciarComoFernandaAsync(db, ProcessoComDoisFormularios);
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement("resposta") });
        Result<ReciboDaInscricaoDto> enviado = await _publicado.EnviarAsync(db, ProcessoComDoisFormularios, pedido, etag, "00000301");
        enviado.IsSuccess.Should().BeTrue();
        await ConferirDoisFormulariosAsync();
        await PrepararOutroAsync();
    }

    private async Task PrepararOutroAsync()
    {
        CenarioDoEncerramentoDoPrazo outro = new(fixture);
        Outro = outro;
        await outro.PrepararAsync();
        PreenchimentoDoOutroProcesso = outro.PreenchimentoId;
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        ProcessoComUmFormulario = await leitura.Inscricoes.Where(i => i.Id == outro.InscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
        await ConferirOutroAsync(leitura, outro);
    }

    private async Task ConferirOutroAsync(UniPlusDbContext leitura, CenarioDoEncerramentoDoPrazo outro)
    {
        ProcessoComUmFormulario.Should().NotBe(ProcessoComDoisFormularios);
        PreenchimentoDoOutroProcesso.Should().NotBeEmpty();
        PreenchimentoDoFormularioRecord preenchimento = await leitura.PreenchimentosDoFormulario.SingleAsync(p => p.Id == PreenchimentoDoOutroProcesso);
        preenchimento.Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        preenchimento.EnviadoEm.Should().NotBeNull();
        preenchimento.FormularioCodigo.Should().Be(FormularioDeTeste.CodigoDaInscricao);
        preenchimento.PrazoEncerradoNoFim.Should().BeNull();
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos = await new PrazoDoFormularioResolver(ProcessoSeletivoRepositoryDeTeste.Criar(leitura), CenarioDeInscricaoPublicada.RegistroCodecs).PrazosAsync(ProcessoComUmFormulario, CancellationToken.None);
        prazos.IsSuccess.Should().BeTrue();
        prazos.Value!.Single(p => p.Key.Valor == preenchimento.FormularioCodigo).Value.Fim.Should().BeBefore(Agora);
        (await _publicado.NovoRepositorioDeComprovantes(leitura).ObterComprovantesAsync([outro.InscricaoId], CancellationToken.None)).Should().NotBeEmpty();
    }

    private async Task ConferirDoisFormulariosAsync()
    {
        (Inscricao inscricao, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _publicado.RelerAsync(ProcessoComDoisFormularios);
        comprovantes.Should().NotBeEmpty();
        InscricaoDoProcesso = inscricao.Id;
        await ConferirAusenciaDeDocumentosAsync(inscricao.Id);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        List<PreenchimentoDoFormularioRecord> preenchimentos = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao.Id).ToListAsync();
        preenchimentos.Select(p => p.FormularioCodigo).Should().BeEquivalentTo([FormularioDeTeste.CodigoDaInscricao, Complemento]);
        preenchimentos.Should().OnlyContain(p => p.Id != Guid.Empty && p.Situacao == SituacaoDoPreenchimento.Enviado && p.EnviadoEm != null && p.PrazoEncerradoNoFim == null);
        PreenchimentosDoProcesso = [.. preenchimentos.Select(p => p.Id)];
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos = await new PrazoDoFormularioResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), CenarioDeInscricaoPublicada.RegistroCodecs).PrazosAsync(ProcessoComDoisFormularios, CancellationToken.None);
        prazos.IsSuccess.Should().BeTrue();
        prazos.Value!.Where(p => preenchimentos.Select(f => f.FormularioCodigo).Contains(p.Key.Valor)).Should().HaveCount(2).And.OnlyContain(p => p.Value.Fim < Agora);
    }
    private async Task ConferirAusenciaDeDocumentosAsync(Guid inscricao)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        (await db.ApresentacoesDeDocumento.AnyAsync(d => d.InscricaoId == inscricao)).Should().BeFalse();
        (await db.ArquivosDaApresentacao.AnyAsync(a => a.InscricaoId == inscricao)).Should().BeFalse();
        (await db.Set<HistoricoDoDocumento>().AnyAsync(h => h.InscricaoId == inscricao)).Should().BeFalse();
    }

}
