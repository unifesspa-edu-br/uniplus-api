namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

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

public sealed class ClassificacaoDosDtosDaApuracaoTests
{
    [Fact]
    public void Conferir_DtosDaApuracao_UsaClassificacaoDoModeloDaSelecao()
    {
        DbContextOptions<Contexto> opcoes = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo;Username=x;Password=x")
            .UseSnakeCaseNamingConvention().Options;
        using Contexto contexto = new(opcoes);
        IModel modelo = contexto.GetService<IDesignTimeModel>().Model;
        IReadOnlyDictionary<string, ClassificacaoDeProtecao> mapa = ConferenciaDaClassificacaoDoModelo.Classificacoes(modelo);
        mapa["selecao.inscricoes.numero_inscricao"].Should().Be(ClassificacaoDeProtecao.Interno);
        ConferenciaDoDtoClassificado.Conferir([typeof(ApuracaoDaInscricaoDto), typeof(IdentificadorDaInscricaoDto), typeof(ParecerVigenteDaApuracaoDto)], mapa).Should().BeEmpty();
        ConferenciaDoDtoClassificado.Conferir([typeof(PessoaDoResultadoPreliminarDto)], mapa).Should().BeEmpty();
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
