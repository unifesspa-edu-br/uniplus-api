namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusasIndependentesDaBancaAoCongelarTests
{
    [Fact]
    public async Task Publicacao_CorPretaEPardaNaMesmaCondicao_RecusaPublicoImpossivel()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo fictício");
        DadoColetado cor = DadoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        processo.DefinirItens([cor]).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = FalhaDeLeituraERecusasEstruturaisTests.AcrescentarEtapa(processo);
        etapa.DefinirBancas([]);
        etapa.DefinirCondicaoDoPublico(CorPretaEParda());
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);

        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/etapas/1/condicaoDoPublico", "Etapa.CondicaoDoPublicoImpossivel"));
    }

    private static PredicadoDnf CorPretaEParda() => PredicadoDnf.CriarDeCondicoesAgrupadas([
        (0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!),
        (0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PARDA")).Value!),
    ]).Value!;

    [Fact]
    public async Task OpcaoRemovidaEMinimoDeBancas_AcumulamNaPublicacao()
    {
        ProcessoSeletivo processo = Processo(exigeDuas: true);
        EtapaProcesso etapa = FalhaDeLeituraERecusasEstruturaisTests.AcrescentarEtapa(processo);
        FalhaDeLeituraERecusasEstruturaisTests.ExigirDuasBancas(etapa);
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());
        DeclararModalidadeNasBancas(processo, servicos);
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/formularios/0/itens/36/precondicao/0/0/valor", "PredicadoDnf.ValorForaDoDominio"),
            ("/cronograma/fases/0/bancasRequeridas/0", "Banca.TipoExigeMaisDeUmaBanca"),
            ("/etapas/1/bancas/0", "Banca.TipoExigeMaisDeUmaBanca"));
    }

    private static void DeclararModalidadeNasBancas(ProcessoSeletivo processo, ServicosDoCongelamentoDeTeste servicos)
    {
        foreach (IdentidadeDaBanca identidade in processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, [ModalidadeDaConvocacaoCopiada.Criar("LB_PPI", Guid.CreateVersion7())], []));
        servicos.Modalidades.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([CadastrosVivos.Modalidade("LB_PPI")]);
    }

    [Fact]
    public async Task OpcaoRemovidaEBancaIncompativel_AcumulamNaPublicacao()
    {
        ProcessoSeletivo processo = Processo();
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(i => i.Chave.Valor == "analise");
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        EtapaProcesso etapa = FalhaDeLeituraERecusasEstruturaisTests.AcrescentarEtapa(processo);
        FalhaDeLeituraERecusasEstruturaisTests.TornarBancaIncompativel(etapa);
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/formularios/0/itens/36/precondicao/0/0/valor", "PredicadoDnf.ValorForaDoDominio"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/etapas/1/bancas/0/tipoBancaCodigo", "Banca.PapelIncompativelComEtapaDeConferencia"));
    }

    [Fact]
    public async Task OpcaoRemovidaSozinha_RecusaSomenteALeitura()
    {
        ProcessoSeletivo processo = Processo();
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(i => i.Chave.Valor == "analise");
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/formularios/0/itens/36/precondicao/0/0/valor", "PredicadoDnf.ValorForaDoDominio"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"));
    }

    [Fact]
    public async Task OpcaoRemovidaEVinculoInvalido_AcumulamNaPublicacao()
    {
        ProcessoSeletivo processo = Processo();
        processo.CronogramaFases[0].RetificarPreAnalise("ausente");
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/formularios/0/itens/36/precondicao/0/0/valor", "PredicadoDnf.ValorForaDoDominio"),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/condicoes/0/0/codigoDoDado", "PredicadoDnf.DadoNaoColetadoPeloProcesso"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/cronograma/fases/0/etapaDePreAnaliseChave", "ProcessoSeletivo.VinculoDePreAnaliseIncoerente"));
    }

    [Fact]
    public async Task OpcaoRemovidaEVinculoInvalidoSemOutrasRecusas_AcumulamNaPublicacao()
    {
        ProcessoSeletivo processo = Processo();
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(i => i.Chave.Valor == "analise");
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        processo.CronogramaFases[0].RetificarPreAnalise("ausente");
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/formularios/0/itens/36/precondicao/0/0/valor", "PredicadoDnf.ValorForaDoDominio"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/cronograma/fases/0/etapaDePreAnaliseChave", "ProcessoSeletivo.VinculoDePreAnaliseIncoerente"));
    }

    [Fact]
    public async Task OpcaoRemovidaEDadoIndisponivel_RecusamJuntos()
    {
        ProcessoSeletivo processo = Processo();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/formularios/0/itens/36/precondicao/0/0/valor", "PredicadoDnf.ValorForaDoDominio"),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/condicoes/0/0/codigoDoDado", "PredicadoDnf.DadoNaoColetadoPeloProcesso"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"));
    }

    private static ProcessoSeletivo Processo(bool exigeDuas = false)
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("analise").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: exigeDuas), [], BancasDeTeste.Regra());
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", [banca], out _);
        processo.IdentidadesDasBancas.Single(identidade => identidade.Id == banca.Id).ConciliarDeclaracao(
            new(banca.Chave, null, [ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Verificar", 1, Predicado("DADO_POSTERIOR", true))]));
        DadoColetado fonte = DadoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        DadoColetado item = DadoColetadoDeTeste.Coletando(DadoCitadoDeTeste.Dado, 1).ExibidoQuando(Predicado("COR_RACA", "PRETA")).Construir();
        processo.DefinirItens([fonte, item]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static PredicadoDnf Predicado(string dado, object valor) => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    [Fact]
    public async Task DadoIndisponivel_RecusaQuandoOpcaoExiste()
    {
        ProcessoSeletivo processo = Processo();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo(false));
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/condicoes/0/0/codigoDoDado", "PredicadoDnf.DadoNaoColetadoPeloProcesso"));
    }

    private static IDadoCandidatoReader Catalogo(bool remover = true)
    {
        DadoCandidatoView dado = DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        DadoCandidatoView posterior = dado with { Codigo = "DADO_POSTERIOR", Binding = "CAMPO_FORMULARIO:DADO_POSTERIOR", PontoResolucao = "RESULTADO_FINAL" };
        DadoCandidatoView[] dados = [.. CatalogoDoConjuntoBasico.Com([dado, posterior]).Select(f =>
            remover && f.Codigo == "COR_RACA" ? f with { ValoresDominio = ["BRANCA"] } : f)];
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        return leitor;
    }
}
