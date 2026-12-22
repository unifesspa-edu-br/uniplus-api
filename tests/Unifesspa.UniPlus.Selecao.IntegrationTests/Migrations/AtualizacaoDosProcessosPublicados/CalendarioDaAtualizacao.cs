namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

internal static class CalendarioDaAtualizacao
{
    internal static async Task CadastrarComCoberturaAsync(IServiceProvider servicos)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        CalendarioDiasUteis anterior = await banco.CalendariosDiasUteis.Include(c => c.DiasNaoUteis).SingleAsync(c => c.Vigente);
        if (anterior.Cobertura is { } cobertura && cobertura.Contem(new DateOnly(2026, 1, 1)) && cobertura.Contem(new DateOnly(2027, 12, 31)))
            return;
        DiaNaoUtilCriacao[] dias = [.. anterior.DiasNaoUteis.Select(d => new DiaNaoUtilCriacao(d.Abrangencia.Codigo(), d.MunicipioIbge, d.MunicipioNome, d.MunicipioUf, d.Data, d.Descricao, d.Uf))];
        Result<CalendarioDiasUteis> criacao = CalendarioDiasUteis.Criar("Calendário com cobertura 2026-2027", new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31), dias);
        criacao.IsSuccess.Should().BeTrue();
        CalendarioDiasUteis novo = criacao.Value!;
        novo.MarcarVigente().IsSuccess.Should().BeTrue();
        anterior.MarcarNaoVigente();
        banco.CalendariosDiasUteis.Add(novo);
        await banco.SaveChangesAsync();
    }

}
