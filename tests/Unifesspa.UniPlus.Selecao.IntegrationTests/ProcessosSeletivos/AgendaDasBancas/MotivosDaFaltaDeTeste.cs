namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>Motivos fictícios que o teste dá à etapa da banca, na primeira versão do edital, e retira ao terminar.</summary>
internal sealed class MotivosDaFaltaDeTeste(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca) : IAsyncDisposable
{
    internal const string Descricao = "Motivo fictício da presença.";
    private readonly List<Guid> _motivos = [];

    private UniPlusDbContext Banco => cenario.Contexto;

    /// <summary>Dá à etapa um motivo do sentido informado e devolve o identificador com que se registra a falta.</summary>
    internal async Task<Guid> IncluirAsync(SentidoDoMotivo sentido = SentidoDoMotivo.Desfavoravel)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.NotaDaEtapa.Codigo(),
            $"PRESENCA_{Guid.NewGuid():N}".ToUpperInvariant(), Descricao, null, sentido)).Value!;
        Banco.Add(motivo);
        await Banco.SaveChangesAsync();
        _motivos.Add(motivo.Id);
        await Banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo
                (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao, subclassificacao, sentido,
                 etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {cenario.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {banca.EtapaId!.Value}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}
            """);
        return motivo.Id;
    }

    public async ValueTask DisposeAsync()
    {
        await Banco.MotivosDeDecisaoDoProcesso.Where(motivo => _motivos.Contains(motivo.MotivoDeDecisaoOrigemId)).ExecuteDeleteAsync();
        await Banco.MotivosDeDecisao.Where(motivo => _motivos.Contains(motivo.Id)).ExecuteDeleteAsync();
    }
}
