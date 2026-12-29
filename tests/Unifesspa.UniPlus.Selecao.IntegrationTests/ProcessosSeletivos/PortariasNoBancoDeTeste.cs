namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class PortariasNoBancoDeTeste
{
    private static readonly PessoaDaBanca Autora = new("emissor", "autora-da-portaria");

    internal static async Task<PortariaDeDesignacao> CadastrarAsync(
        UniPlusDbContext contexto, Guid processoId, string numero, params Guid[] analises)
    {
        DateOnly hoje = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        PortariaDeDesignacao portaria = PortariaDeDesignacao.Cadastrar(processoId, new(numero, hoje, analises), hoje).Value!;
        contexto.Add(portaria);
        await contexto.SaveChangesAsync();
        return portaria;
    }

    /// <summary>
    /// Grava a pessoa na portaria, com o termo verificado, antes de qualquer designação dela: o banco recusa a linha com portaria
    /// de quem não consta nela. Quem já consta é devolvido como está.
    /// </summary>
    internal static async Task<PessoaDaPortaria> IncluirAsync(UniPlusDbContext contexto, Guid portariaId, PessoaDaBanca pessoa, Guid? analiseId = null)
    {
        PortariaDeDesignacao portaria = await contexto.Set<PortariaDeDesignacao>().Include(p => p.Analises).Include(p => p.Pessoas)
            .SingleAsync(p => p.Id == portariaId);
        if (portaria.Pessoas.FirstOrDefault(p => p.Pessoa.Emissor == pessoa.Emissor && p.Pessoa.ContaId == pessoa.ContaId) is { } conhecida)
        {
            return conhecida;
        }

        return await GravarPessoaAsync(contexto, portaria, pessoa, analiseId ?? portaria.Analises.First().AnaliseId);
    }

    /// <summary>Grava a pessoa como incluída pela análise informada, numa portaria de mais de uma análise.</summary>
    internal static async Task<PessoaDaPortaria> IncluirNaAnaliseAsync(
        UniPlusDbContext contexto, Guid portariaId, PessoaDaBanca pessoa, Guid analiseId)
    {
        PortariaDeDesignacao portaria = await contexto.Set<PortariaDeDesignacao>().Include(p => p.Analises).Include(p => p.Pessoas)
            .SingleAsync(p => p.Id == portariaId);
        return await GravarPessoaAsync(contexto, portaria, pessoa, analiseId);
    }

    private static async Task<PessoaDaPortaria> GravarPessoaAsync(
        UniPlusDbContext contexto, PortariaDeDesignacao portaria, PessoaDaBanca pessoa, Guid analiseId)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        TermoAssinadoDaBanca termo = TermoVerificado(portaria, pessoa, agora);
        contexto.Add(termo);
        // Cópia: a mesma instância não pode pertencer à pessoa da portaria e à designação.
        PessoaDaPortaria incluida = portaria.Incluir(new(pessoa with { }, termo.Id, analiseId, Autora, agora)).Value!;
        await contexto.SaveChangesAsync();
        return incluida;
    }

    private static TermoAssinadoDaBanca TermoVerificado(PortariaDeDesignacao portaria, PessoaDaBanca pessoa, DateTimeOffset agora)
    {
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.IniciarPendente(
            new(portaria.ProcessoSeletivoId, portaria.Id, 100, agora.AddHours(1), Autora)).Value!;
        termo.EnviarParaVerificacao(portaria.Id, pessoa, "etiqueta", agora);
        termo.RegistrarVerificado(100, new string('a', 64), agora, termo.ChaveDefinitivaPrevista);
        return termo;
    }
}
