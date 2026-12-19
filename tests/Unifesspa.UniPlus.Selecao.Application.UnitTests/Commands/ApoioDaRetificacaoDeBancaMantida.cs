namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

internal static class ApoioDaRetificacaoDeBancaMantida
{
    internal static JsonObject Documento(CenarioDeRetificacaoPublicada cenario, bool incluirChaveDaFase = true)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"bancasRequeridas":[]}]},"etapas":[{"bancas":[]}]}""")!.AsObject();
        documento["cronograma"]!["fases"]![0]!["chave"] = fase.Chave.Valor;
        documento["cronograma"]!["fases"]![0]!["inicio"] = "2026-01-01T00:00:00Z";
        documento["cronograma"]!["fases"]![0]!["fim"] = "2026-01-31T00:00:00Z";
        documento["etapas"]![0]!["chave"] = etapa.Chave.Valor;
        if (incluirChaveDaFase) documento["etapas"]![0]!["faseChave"] = fase.Chave.Valor;
        documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(BancaDeclarada(fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista).Chave.Valor));
        documento["etapas"]![0]!["bancas"]!.AsArray().Add(BancaDeclarada(etapa.Bancas.Single().Chave.Valor));
        return documento;
    }

    internal static JsonObject Banca(JsonObject documento, bool naEtapa) => naEtapa
        ? documento["etapas"]![0]!["bancas"]![0]!.AsObject()
        : documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!.AsObject();

    internal static string ChaveDaBanca(CenarioDeRetificacaoPublicada cenario, bool naEtapa) => naEtapa
        ? cenario.Processo.Etapas.Single().Bancas.Single().Chave.Valor
        : cenario.Processo.CronogramaFases.Single().BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista).Chave.Valor;

    internal static CenarioDeRetificacaoPublicada CenarioComBancasExistentes(bool comConfiguracaoPublicada = true, bool duasModalidades = false)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        if (duasModalidades) PrepararDuasModalidades(processo);
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista, ChaveLocal.Criar("entrevista_da_etapa").Value!)]);
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        DeclararModalidadeDaBancaDaEtapa(processo);
        if (duasModalidades) DeclararDuasModalidades(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        if (comConfiguracaoPublicada) cenario.ComConfiguracaoPublicadaDoProcesso();
        if (duasModalidades) ConfigurarCatalogoDeDuasModalidades(cenario);
        ConfigurarCronograma(cenario, processo, comConfiguracaoPublicada);
        ConfigurarTipos(cenario, incluirHomologacao: false);
        return cenario;
    }

    private static void ConfigurarCronograma(CenarioDeRetificacaoPublicada cenario, ProcessoSeletivo processo, bool comConfiguracaoPublicada)
    {
        FaseCronograma fasePublicada = FasesDoCronogramaDeTeste.CopiaDaFase(processo.CronogramaFases.Single());
        fasePublicada.IncluirBancas(comConfiguracaoPublicada
            ? [.. processo.CronogramaFases.Single().BancasRequeridas]
            : [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)]);
        cenario.ComCronogramaPublicado([fasePublicada]);
        cenario.ComUnidadesVivas(processo.CronogramaFases.Single().UnidadeResponsavel!, new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
    }

    private static void PrepararDuasModalidades(ProcessoSeletivo processo)
    {
        processo.DefinirDistribuicaoVagas([PublicoDaEtapaNaRetificacaoTests.OfertaComDuasModalidades()], DadosDeModalidadeDeTeste.DoCatalogo);
        ProcessoSeletivoConformeBuilder.DefinirPreenchimentoDeDuasModalidades(processo);
        processo.Etapas.Single().DefinirCondicaoDoPublico(PredicadoDnf.CriarDeCondicoesAgrupadas([
            (0, CondicaoDnf.Criar("MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement("AC")).Value!),
            (1, CondicaoDnf.Criar("MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement("LB_PPI")).Value!),
        ]).Value!);
    }

    private static void DeclararDuasModalidades(ProcessoSeletivo processo)
    {
        foreach (IdentidadeDaBanca identidade in processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(identidade.ComoDeclarada() with { Modalidades = [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC")), ModalidadeDaConvocacaoCopiada.Criar("LB_PPI", CadastrosVivos.IdentidadeDe("LB_PPI"))] });
    }

    internal static void ConfigurarCatalogoDeDuasModalidades(CenarioDeRetificacaoPublicada cenario)
    {
        IDadoCandidatoReader catalogo = CadastrosVivos.CatalogoDeDados();
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade());
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. dados, dados.Single(d => d.Codigo == "DESEJA_NOME_SOCIAL") with { Codigo = "OPTOU_PELAS_COTAS_DA_LEI" }]);
        cenario.Servicos.ComCatalogoDeDados(catalogo);
    }

}
