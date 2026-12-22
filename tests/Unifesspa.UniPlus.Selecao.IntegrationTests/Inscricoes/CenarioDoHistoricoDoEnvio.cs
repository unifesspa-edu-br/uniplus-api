namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A inscrição da Fernanda num processo publicado que pede todo tipo de resposta: texto, opção, lista, município, endereço, número de
/// documento, dado de cifra individual, pessoa da família e termo que se pode deixar de aceitar. Cada envio acontece num minuto diferente.
/// </summary>
internal sealed class CenarioDoHistoricoDoEnvio
{
    internal const string Edicoes = "EDICOES_DO_ENEM";
    internal const string TermoFacultativo = "TERMO_FACULTATIVO";
    internal const string Familia = "COMPOSICAO_FAMILIAR";
    private const string Numero = "00004078";

    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

    public CenarioDoHistoricoDoEnvio(InscricaoDbFixture fixture) => Cenario = new CenarioDeInscricaoPublicada(fixture, _relogio);

    public CenarioDeInscricaoPublicada Cenario { get; }

    public Guid ProcessoId { get; private set; }

    public DateTimeOffset UltimoEnvio => _relogio.GetUtcNow();

    /// <summary>Publica o processo, inicia a inscrição e devolve o pedido completo do primeiro envio.</summary>
    public async Task<InscricaoRequest> PrepararAsync(string nome)
    {
        ProcessoSeletivo processo = Processo(nome);
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement> { [Edicoes] = Valor(new[] { "2024", "2025" }) });
        AceiteDeTermoInput declaracao = pedido.Aceites![0];
        processo.DefinirTermos([ExemploDeProcessoSeletivoEntrada.Termo(declaracao.Codigo!, 0), ExemploDeProcessoSeletivoEntrada.Termo(TermoFacultativo, 1, null, Obrigatoriedade.Nunca)])
            .IsSuccess.Should().BeTrue();
        await using UniPlusDbContext db = Cenario.CriarDbContext();
        (ProcessoId, _) = await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, OpcoesDoGenero());
        await Cenario.IniciarComoFernandaAsync(db, ProcessoId);
        return pedido with { Aceites = [declaracao, declaracao with { Codigo = TermoFacultativo }] };
    }

    /// <summary>Envia num contexto novo, um minuto depois do envio anterior, e exige que o envio seja aceito.</summary>
    public async Task<Inscricao> EnviarAsync(InscricaoRequest pedido)
    {
        await using UniPlusDbContext db = Cenario.CriarDbContext();
        Result<ReciboDaInscricaoDto> envio = await TentarEnviarAsync(db, pedido);
        envio.IsSuccess.Should().BeTrue(string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        return (await Cenario.RelerAsync(ProcessoId)).Inscricao;
    }

    public async Task<Result<ReciboDaInscricaoDto>> TentarEnviarAsync(UniPlusDbContext db, InscricaoRequest pedido)
    {
        _relogio.Advance(TimeSpan.FromMinutes(1));
        (Inscricao atual, _) = await Cenario.RelerAsync(ProcessoId);
        return await Cenario.EnviarAsync(db, ProcessoId, pedido, atual.ETag, Numero);
    }

    public async Task<List<HistoricoDaResposta>> HistoricoAsync() => await HistoricoAsync((await Cenario.RelerAsync(ProcessoId)).Inscricao.Id);

    public async Task<List<HistoricoDaResposta>> HistoricoAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext db = Cenario.CriarDbContext();
        return await db.Set<HistoricoDaResposta>().AsNoTracking().Where(h => h.InscricaoId == inscricaoId).OrderBy(static h => h.Id).ToListAsync();
    }

    /// <summary>Só o que o último envio registrou.</summary>
    public async Task<List<HistoricoDaResposta>> HistoricoDoUltimoEnvioAsync() =>
        [.. (await HistoricoAsync()).Where(h => h.RegistradoEm == UltimoEnvio)];

    internal static InscricaoRequest Com(InscricaoRequest pedido, params (string Dado, object Valor)[] respostas)
    {
        Dictionary<string, JsonElement> novas = new(pedido.Respostas!, StringComparer.Ordinal);
        foreach ((string dado, object valor) in respostas) novas[dado] = Valor(valor);
        return pedido with { Respostas = novas };
    }

    internal static InscricaoRequest ComFamilia(InscricaoRequest pedido, params (string Id, string Rg, string Parentesco)[] pessoas) =>
        pedido with
        {
            Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal)
            {
                [Familia] = [.. pessoas.Select(static p => new OcorrenciaDeGrupoInscricaoInput(p.Id, new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["RG_NUMERO_MEMBRO"] = Valor(p.Rg),
                    ["PARENTESCO_MEMBRO_FAMILIA"] = Valor(p.Parentesco),
                }))],
            },
        };

    internal static object Endereco(string logradouro) =>
        new { cep = "68500000", logradouro, bairro = "Bairro Modelo", cidade = new { codigoIbge = "1504208", uf = "PA" } };

    private static JsonElement Valor(object valor) => JsonSerializer.SerializeToElement(valor);

    private static Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> OpcoesDoGenero() => new(StringComparer.Ordinal)
    {
        ["IDENTIDADE_GENERO"] = [new("PREFIRO_NAO_INFORMAR", "Prefiro não informar.", 0), new("PESSOA_CIS", "Pessoa cis.", 1)],
    };

    private static ProcessoSeletivo Processo(string nome)
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando(Edicoes, 2).DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComRotulo("Edições do ENEM").ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).NaSecao(FormularioDeTeste.Secao).Construir();
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nome, camposAdicionais: [campo],
            enem: (("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas"), 2027));
        processo.DefinirOpcoesDoDado(Edicoes, [new(0, "2024", "ENEM 2024"), new(1, "2025", "ENEM 2025"), new(2, "2027", "ENEM 2027")],
            quantidadeMinimaDeEscolhas: null, quantidadeMaximaDeEscolhas: 3,
            new DadoDoCatalogoParaOpcoes(OpcoesVemDoProcesso: true, AceitaVariosValores: true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao)
            .IsSuccess.Should().BeTrue();
        return processo;
    }
}
