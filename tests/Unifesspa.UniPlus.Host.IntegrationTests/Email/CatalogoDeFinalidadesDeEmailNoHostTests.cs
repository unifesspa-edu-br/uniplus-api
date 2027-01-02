namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Autorizacao.Application;
using Unifesspa.UniPlus.Configuracao.Application;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Registro;

internal static class FinalidadesEsperadas
{
    public static bool ContribuidaPelaConfiguracao(string finalidade) =>
        finalidade.StartsWith("catalogo.", StringComparison.Ordinal) || finalidade == "assinantes.convite-de-aceite";

    public static bool ContribuidaPelaSelecao(string finalidade) => finalidade.StartsWith("selecao.", StringComparison.Ordinal);

    public static bool ContribuidaPelaAutorizacao(string finalidade) =>
        !ContribuidaPelaConfiguracao(finalidade) && !ContribuidaPelaSelecao(finalidade);

    public static readonly string[] Todas =
    [
        "perfil.permissoes_removidas",
        "perfil.versao_cancelada_pela_remocao",
        "perfil.aprovacoes_descartadas",
        "perfil.revisao_das_concessoes_aberta",
        "perfil.revisao_das_concessoes_faltam_48_horas",
        "perfil.revisao_das_concessoes_faltam_24_horas",
        "perfil.concessao_retida_na_migracao",
        "perfil.perfil_suspenso",
        "perfil.permissao_reclassificada",
        "perfil.escopo_da_permissao_alterado",
        "perfil.divergencia_da_governanca",
        "perfil.versao_pendente_apta",
        "perfil.migracoes_aguardando_protecao_de_dados",
        "perfil.decisoes_enviadas_com_recusas",
        "perfil.concessao_migrada",
        "perfil.concessao_revogada",
        "perfil.revogacoes_na_migracao",
        "perfil.versao_encerrada",
        "perfil.advertencia_de_fim_da_migracao",
        "perfil.pedido_devolvido_pela_revisao",
        "perfil.pedido_devolvido_por_termo_exigido",
        "perfil.providencia_solicitada",
        "perfil.providencia_respondida",
        "perfil.providencia_atendida",
        "perfil.concessao_revogada_no_atendimento",
        "pedido.aceite_pendente",
        "pedido.fila_do_gestor",
        "pedido.fila_da_protecao_de_dados",
        "pedido.aprovado",
        "pedido.recusado",
        "pedido.cancelado",
        "pedido.aceite_do_termo_pendente",
        "catalogo.protecao.solicitacao",
        "catalogo.protecao.solicitacao.manifestacao",
        "catalogo.protecao.aceite",
        "assinantes.convite-de-aceite",
        "instalacao.codigo",
        "selecao.sessao-agendada",
        "selecao.sessao-alterada",
        "selecao.codigo-de-confirmacao-do-email",
        "selecao.pre-analise-sem-conclusao",
    ];
}

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class CatalogoDeFinalidadesDeEmailNoHostTests(MonolitoComMailpitFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registro_NoHost_RecusaFinalidadeDesconhecida(bool converter)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        IRegistroDePedidosDeEmail registro = escopo.ServiceProvider.GetRequiredService<IRegistroDePedidosDeEmail>();
        registro.Should().BeOfType<RegistroDeEmailsDeTeste>();
        EnviarEmail email = EnviarEmail.Para(Email.Criar("helena@example.org").Value!, "Assunto", "Texto", "<p>Texto</p>", "desconhecida");
        Func<Task> acao = converter
            ? async () => await registro.ConverterAsync([email], CancellationToken.None)
            : async () => await registro.RegistrarAsync([email], CancellationToken.None);
        await acao.Should().ThrowAsync<ArgumentException>().WithMessage("Há finalidades de e-mail fora do catálogo.*");
    }

    [Fact]
    public void Catalogo_NoHost_ContemAsFinalidadesEsperadas()
    {
        CatalogoDeFinalidadesDeEmail catalogo = fixture.Factory.Services.GetRequiredService<CatalogoDeFinalidadesDeEmail>();

        catalogo.Todas.Should().BeEquivalentTo(FinalidadesEsperadas.Todas);
        catalogo.Todas.Should().HaveCount(41);
    }

    [Fact]
    public void Modulos_NoHost_ContribuemUmaVezCada()
    {
        IEnumerable<IFinalidadesDeEmailDoModulo> modulos = fixture.Factory.Services.GetServices<IFinalidadesDeEmailDoModulo>();
        ModulosEmissoresDeEmailEsperados esperados = fixture.Factory.Services.GetRequiredService<ModulosEmissoresDeEmailEsperados>();

        modulos.Should().HaveCount(3);
        esperados.Modulos.Should().BeEquivalentTo("Autorizacao", "Configuracao", "Selecao");
        modulos.Where(m => m.Finalidades.Count > 0).Select(m => m.Modulo).Should().BeEquivalentTo(esperados.Modulos);
        modulos.Select(m => m.GetType().Assembly).Should().BeEquivalentTo(new[]
        {
            typeof(AutorizacaoApplicationServiceRegistration).Assembly,
            typeof(ConfiguracaoApplicationServiceRegistration).Assembly,
            typeof(SelecaoApplicationServiceRegistration).Assembly,
        });
    }
}

public sealed class CatalogoSemContribuicaoDeModuloTests
{

    [Fact]
    public void Catalogo_SemAutorizacao_NaoReconheceSuasFinalidades()
    {
        ServiceCollection servicos = new();
        servicos.AddConfiguracaoApplication();
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        CatalogoDeFinalidadesDeEmail catalogo = new(provedor.GetServices<IFinalidadesDeEmailDoModulo>());

        catalogo.Todas.Should().BeEquivalentTo(FinalidadesEsperadas.Todas.Where(FinalidadesEsperadas.ContribuidaPelaConfiguracao));
        FinalidadesEsperadas.Todas.Where(e => !FinalidadesEsperadas.ContribuidaPelaConfiguracao(e))
            .Should().OnlyContain(e => !catalogo.Reconhece(e));
    }

    [Fact]
    public void Catalogo_SemConfiguracao_NaoReconheceSuasFinalidades()
    {
        ServiceCollection servicos = new();
        servicos.AddAutorizacaoApplication();
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        CatalogoDeFinalidadesDeEmail catalogo = new(provedor.GetServices<IFinalidadesDeEmailDoModulo>());

        catalogo.Todas.Should().BeEquivalentTo(FinalidadesEsperadas.Todas.Where(FinalidadesEsperadas.ContribuidaPelaAutorizacao));
        FinalidadesEsperadas.Todas.Where(e => !FinalidadesEsperadas.ContribuidaPelaAutorizacao(e))
            .Should().OnlyContain(e => !catalogo.Reconhece(e));
    }
}
