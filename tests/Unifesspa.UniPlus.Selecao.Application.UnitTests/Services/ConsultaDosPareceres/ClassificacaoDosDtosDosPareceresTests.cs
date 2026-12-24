namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class ClassificacaoDosDtosDosPareceresTests
{
    [Fact(DisplayName = "A proteção declarada em cada campo da consulta dos pareceres não fica abaixo da classificação da coluna de origem")]
    public void Conferir_DtosDaConsultaDosPareceres_SemDivergencia()
    {
        DbContextOptions<Contexto> opcoes = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo;Username=x;Password=x")
            .UseSnakeCaseNamingConvention().Options;
        using Contexto contexto = new(opcoes);
        IModel modelo = contexto.GetService<IDesignTimeModel>().Model;
        IReadOnlyDictionary<string, ClassificacaoDeProtecao> mapa = ConferenciaDaClassificacaoDoModelo.Classificacoes(modelo);

        ConferenciaDoDtoClassificado.Conferir([typeof(InscricaoComParecerDto), typeof(CursoDaInscricaoAvaliadaDto), typeof(ParecerRelidoDto),
            typeof(IdentificadorDaInscricaoAvaliadaDto)], mapa).Should().BeEmpty();
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
