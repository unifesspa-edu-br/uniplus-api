namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// O julgamento do recurso que uma inscrição nova apresentou em um prazo próprio, em um processo publicado que já tem as
/// bancas. A decisão contestada é a classificação de uma fase fictícia.
/// </summary>
internal static class JulgamentoComRecursoNoBanco
{
    /// <summary>Grava o recurso e o julgamento encaminhado a cada uma das bancas, na ordem dada.</summary>
    internal static Task<JulgamentoDeRecurso> GravarAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fimDoPrazo, params Guid[] bancas) =>
        GravarContraAsync(servicos, cenario, pessoa, fimDoPrazo, CenarioDoRecursoGravado.Classificacao, bancas);

    /// <summary>Grava o julgamento de um recurso contra a decisão informada, que diz a matéria julgada.</summary>
    internal static async Task<JulgamentoDeRecurso> GravarContraAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, Cpf pessoa, DateTimeOffset fimDoPrazo,
        DecisaoContestada contestada, params Guid[] bancas)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoDoRecurso inscricao = await InscreverAsync(escopo.ServiceProvider, cenario.ProcessoId, pessoa);
        PrazoDeRecurso prazo = await AbrirPrazoAsync(banco, cenario, fimDoPrazo);
        RecursoApresentado recurso = await ApresentarAsync(escopo.ServiceProvider, prazo, inscricao, contestada);
        JulgamentoDeRecurso julgamento = Encaminhado(recurso, cenario.VersaoId, bancas);
        await escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>().AdicionarAsync(julgamento);
        await banco.SaveChangesAsync();
        return julgamento;
    }

    /// <summary>
    /// Grava outro recurso da mesma pessoa contra a mesma decisão, em outro prazo, sem o reunir a julgamento nenhum: quem o reúne é
    /// o consumidor do recurso recebido.
    /// </summary>
    internal static async Task<RecursoApresentado> RecorrerDeNovoAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao cenario, JulgamentoDeRecurso julgamento, DateTimeOffset fimDoPrazo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoDoRecurso inscricao = await banco.ComprovantesInscricao.AsNoTracking().Where(emitido => emitido.InscricaoId == julgamento.InscricaoId)
            .Select(static emitido => new InscricaoDoRecurso(emitido.InscricaoId, emitido.NumeroInscricao, emitido.Id)).SingleAsync();
        PrazoDeRecurso prazo = await AbrirPrazoAsync(banco, cenario, fimDoPrazo);
        return await ApresentarAsync(escopo.ServiceProvider, prazo, inscricao, julgamento.Contestada);
    }

    private static async Task<InscricaoDoRecurso> InscreverAsync(IServiceProvider servicos, Guid processoId, Cpf pessoa)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(pessoa, processoId, conta: $"conta-{Guid.NewGuid():N}");
        string numero = Guid.NewGuid().ToString("N")[..12];
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, numero).ValorEsperado();
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return new(inscricao.Id, numero, comprovante.Id);
    }

    private static async Task<PrazoDeRecurso> AbrirPrazoAsync(
        UniPlusDbContext banco, CenarioDeDesignacaoParaAutorizacao cenario, DateTimeOffset fim)
    {
        Guid documento = await banco.DocumentosAPublicar.Where(confirmado => confirmado.ProcessoSeletivoId == cenario.ProcessoId)
            .Select(static confirmado => confirmado.Id).FirstAsync();
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(-2);
        AtoDoProcesso ato = Resultado(cenario.ProcessoId, documento, inicio);
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, cenario.VersaoId, new(inicio, inicio, fim));
        banco.AddRange(ato, prazo);
        await banco.SaveChangesAsync();
        return prazo;
    }

    private static AtoDoProcesso Resultado(Guid processoId, Guid documentoId, DateTimeOffset publicadoEm) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            Guid.CreateVersion7(), processoId, "RESULTADO", "Resultado", $"{Guid.NewGuid().ToString("N")[..8]}/2026",
            DateOnly.FromDateTime(publicadoEm.UtcDateTime), "Pessoa de Teste", "ceps", "processo-de-teste", documentoId, []),
        publicadoEm).ValorEsperado();

    private static async Task<RecursoApresentado> ApresentarAsync(
        IServiceProvider servicos, PrazoDeRecurso prazo, InscricaoDoRecurso inscricao, DecisaoContestada contestada)
    {
        RecursoApresentado recurso = RecursoApresentado.Criar(
            prazo, inscricao, CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, contestada),
            prazo.InicioDaContagem.AddMinutes(1));
        await servicos.GetRequiredService<IRecursosApresentados>().AdicionarAsync(recurso);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return recurso;
    }

    private static JulgamentoDeRecurso Encaminhado(RecursoApresentado recurso, Guid versaoId, Guid[] bancas)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            recurso.ProcessoSeletivoId, recurso.InscricaoId, recurso.Decisoes[0].Decisao, agora);
        julgamento.Receber(recurso.Decisoes[0]);
        foreach (Guid banca in bancas)
        {
            julgamento.Encaminhar(banca, versaoId, agora).ValorEsperado();
        }

        return julgamento;
    }
}
