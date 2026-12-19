namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MinimoESobreposicaoAoCongelarTests
{
    private static BancaRequerida Banca(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: true), [], BancasDeTeste.Regra());

    private static ProcessoSeletivo Processo(out EtapaProcesso etapa)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", [Banca("primeira"), Banca("segunda")], out _);
        etapa = FalhaDeLeituraERecusasEstruturaisTests.AcrescentarEtapa(processo);
        return processo;
    }

    private static void DefinirCompetencias(ProcessoSeletivo processo, EtapaProcesso etapa)
    {
        Declarar(processo, "primeira", "LB_PPI", "LB_Q");
        Declarar(processo, "segunda", "LB_PPI");
        FalhaDeLeituraERecusasEstruturaisTests.ExigirDuasBancas(etapa);
        Declarar(processo, "banca", "AC", "LB_PPI", "LB_Q");
    }

    private static void Declarar(ProcessoSeletivo processo, string chave, params string[] codigos)
    {
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(banca => banca.Chave.Valor == chave);
        identidade.ConciliarDeclaracao(new(identidade.Chave,
            [.. codigos.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()))], []));
    }

    private static void ConfigurarModalidades(ServicosDoCongelamentoDeTeste servicos)
    {
        IModalidadeReader leitor = CadastrosVivos.Modalidades();
        leitor.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([CadastrosVivos.Modalidade("AC"), CadastrosVivos.Modalidade("LB_PPI"), CadastrosVivos.Modalidade("LB_Q")]);
        servicos.ComModalidades(leitor);
    }

    private static IReadOnlyList<MotivoEscolhidoComOrigem> DeclararAnaliseDocumental(ProcessoSeletivo processo)
    {
        IReadOnlyList<MotivoEscolhidoComOrigem> motivos = AnaliseDocumentalDeTeste.Declarar(processo);
        FaseCronograma fase = processo.CronogramaFases[0];
        FaseCronograma alterada = ComProcedimentoDeAnalise(fase);
        processo.DefinirCronogramaFases([alterada], [], new([])).IsSuccess.Should().BeTrue();
        return motivos;
    }

    private static FaseCronograma ComProcedimentoDeAnalise(FaseCronograma fase)
    {
        RegraRecursoFase recurso = fase.RegraRecurso!;
        RegraRecursoFase regra = RegraRecursoFase.Criar(recurso.Regra,
            ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso }, recurso.ProdutoAncoraId,
            ProcedimentosDeRecurso.De([
                .. recurso.Procedimentos.Itens,
                ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.AnaliseDocumental, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia()),
            ])).Value!;
        return FaseCronograma.Reidratar(fase.Chave, fase.Id,
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
                fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao).ComNome(fase.TipoFaseNome),
            new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel),
            new([.. fase.Produtos], regra, [.. fase.TiposDeDecisao.Select(static tipo => tipo.Codigo())], fase.RegraDeHomologacao),
            [.. fase.BancasRequeridas]);
    }

    private static void ConferirRecusas(Result resultado)
    {
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("Banca.TipoExigeMaisDeUmaBanca");
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0", "Banca.TipoExigeMaisDeUmaBanca"),
            ("/cronograma/fases/0/bancasRequeridas/1", "Banca.TipoExigeMaisDeUmaBanca"),
            ("/etapas/1/bancas/0", "Banca.TipoExigeMaisDeUmaBanca"),
            ("/cronograma/fases/0/bancasRequeridas/1/modalidadesDaConvocacao", "Banca.CompetenciasSobrepostas"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao/0", "Banca.ModalidadeForaDoPublico"),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao/1", "Banca.ModalidadeForaDoPublico"),
            ("/cronograma/fases/0/bancasRequeridas/1/modalidadesDaConvocacao/0", "Banca.ModalidadeForaDoPublico"),
            ("/etapas/1/bancas/0/modalidadesDaConvocacao/1", "Banca.ModalidadeForaDoPublico"),
            ("/etapas/1/bancas/0/modalidadesDaConvocacao/2", "Banca.ModalidadeForaDoPublico"),
            ("/cronograma/fases/0/bancasRequeridas", "Banca.ModalidadeSemAtendimento"));
    }

    [Fact]
    public async Task Publicacao_MinimoSobreposicaoECobertura_AcumulamNaOrdem()
    {
        ProcessoSeletivo processo = Processo(out EtapaProcesso etapa);
        DeclararAnaliseDocumental(processo);
        DefinirCompetencias(processo, etapa);
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        ConfigurarModalidades(servicos);
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        ConferirRecusas(resultado);
    }

    [Fact]
    public async Task Retificacao_MinimoSobreposicaoECobertura_AcumulamNaOrdem()
    {
        ProcessoSeletivo processo = Processo(out EtapaProcesso etapa);
        IReadOnlyList<MotivoEscolhidoComOrigem> motivos = DeclararAnaliseDocumental(processo);
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Para(processo).ComMotivosEscolhidos(new(motivos, 1));
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo, cadastros: cadastros));
        DefinirCompetencias(processo, etapa);
        ConfigurarModalidades(cenario.Servicos);
        (Result resultado, _) = await cenario.RetificarAsync();
        ConferirRecusas(resultado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Congelar_DeclaracoesAusentes_RecusaEmCadaLugar(bool retificacao)
    {
        ProcessoSeletivo processo = Processo(out EtapaProcesso etapa);
        IReadOnlyList<MotivoEscolhidoComOrigem> motivos = DeclararAnaliseDocumental(processo);
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Para(processo).ComMotivosEscolhidos(new(motivos, 1));
        CenarioDeRetificacaoPublicada? cenario = retificacao
            ? CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo, cadastros: cadastros)) : null;
        ServicosDoCongelamentoDeTeste servicos = cenario?.Servicos ?? ServicosDoCongelamentoDeTeste.Para(processo);
        foreach (IdentidadeDaBanca identidade in processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        etapa.DefinirCondicaoDoPublico(null);
        (Result resultado, _) = cenario is null
            ? await servicos.PublicarAsync(processo.Id)
            : await cenario.RetificarAsync();
        ConferirDeclaracoesAusentes(resultado);
    }

    private static void ConferirDeclaracoesAusentes(Result resultado)
    {
        resultado.Errors.Where(static erro => erro.Error.Code is "Banca.ModalidadeDaConvocacaoObrigatoria" or "Etapa.CondicaoDoPublicoObrigatoria")
            .Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
                ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
                ("/cronograma/fases/0/bancasRequeridas/1/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
                ("/cronograma/fases/0/bancasRequeridas/2/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
                ("/etapas/1/bancas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
                ("/etapas/1/condicaoDoPublico", "Etapa.CondicaoDoPublicoObrigatoria"));
    }
}
