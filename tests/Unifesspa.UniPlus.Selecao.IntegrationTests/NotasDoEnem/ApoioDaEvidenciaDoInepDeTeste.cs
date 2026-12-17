namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

internal sealed class ApoioDaEvidenciaDoInepDeTeste(InscricaoDbFixture fixture, Escopo escopo)
{
    public static readonly DateTimeOffset Encerramento = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public static readonly JanelaDaInscricao Periodo = new(Encerramento.AddDays(-1), Encerramento);

    public async Task<GeracaoDeEnvioAoInep> EnviarAsync(DateTimeOffset instante, params Guid[] inscricoes)
    {
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(new(escopo.ProcessoId, escopo.EtapaId, Edicao), escopo.Origem,
            "INEP_ENVIO", "v1", Hash, new("conta-ficticia", null, instante), inscricoes);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.GeracoesDeEnvioAoInep.Add(envio);
        await contexto.SaveChangesAsync();
        return envio;
    }

    public async Task<Guid[]> AcrescentarInscricoesAsync(Guid inscricao)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        InscricaoRecord modelo = await contexto.Inscricoes.SingleAsync(i => i.Id == inscricao);
        RespostaDaInscricaoRecord resposta = await contexto.RespostasDaInscricao.SingleAsync(r => r.InscricaoId == inscricao && r.ValorCodigo == Edicao);
        Guid[] ids = [.. Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid())];
        foreach (Guid id in ids) AdicionarInscricao(contexto, modelo, resposta, id);
        await contexto.SaveChangesAsync();
        return [.. ids.Append(inscricao)];
    }

    private static void AdicionarInscricao(UniPlusDbContext contexto, InscricaoRecord modelo, RespostaDaInscricaoRecord resposta, Guid id)
    {
        contexto.Inscricoes.Add(new InscricaoRecord
        {
            Id = id,
            ProcessoSeletivoId = modelo.ProcessoSeletivoId,
            CpfIndice = SHA256.HashData(id.ToByteArray()),
            ContaId = $"conta-{id:N}",
            EmissorToken = modelo.EmissorToken,
            Situacao = modelo.Situacao,
            VersaoFormularioId = modelo.VersaoFormularioId,
            NumeroInscricao = $"UNI-{id.ToString("N")[..16]}",
            Revisao = 1,
            CreatedAt = modelo.CreatedAt
        });
        contexto.PreenchimentosDoFormulario.Add(new PreenchimentoDoFormularioRecord
        {
            Id = id,
            InscricaoId = id,
            FormularioCodigo = "INSCRICAO",
            FaseChave = "INSCRICAO",
            VersaoConfiguracaoId = modelo.VersaoFormularioId,
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
            CreatedAt = modelo.CreatedAt
        });
        contexto.RespostasDaInscricao.Add(new RespostaDaInscricaoRecord
        {
            Id = Guid.NewGuid(),
            InscricaoId = id,
            PreenchimentoId = id,
            DadoCodigo = resposta.DadoCodigo,
            Origem = resposta.Origem,
            Tipo = resposta.Tipo,
            Posicao = resposta.Posicao,
            ValorCodigo = resposta.ValorCodigo
        });
    }

    public async Task ReceberAsync(GeracaoDeEnvioAoInep envio, int parte, LoteDeNotasDoEnem importacao)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.RecebimentosDePartesDoEnvio.Add(RecebimentoDeParteDoEnvio.Registrar(
            envio.Id, parte, importacao.Id, new("conta-ficticia", null, Encerramento.AddDays(2))));
        await contexto.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<EvidenciasDaInscricaoDoInep>> LerAsync(
        DateTimeOffset instante, string[] edicoes, Guid[]? inscricoes = null)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        LeitorDaEvidenciaDoRetornoDoInep leitor = new(contexto, new LeitorDasEdicoesDoEnem(contexto));
        return await leitor.LerAsync(new(escopo.ProcessoId, escopo.EtapaId, Periodo, instante, edicoes, inscricoes));
    }
}
