namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class ApoioDosIdentificadoresDoFormulario(OperacaoQueCongela operacao)
{
    private readonly CenarioDeRecusaNoCongelamento _cenario = CenarioDeRecusaNoCongelamento.Para(operacao);

    public int IndiceDoItem(string codigo) => FormularioDeTeste.IndiceDoItemDaInscricao(_cenario.Processo, codigo);

    public async Task<Result> PublicarResultadoImportadoAsync()
    {
        ProcessoSeletivo original = _cenario.Processo;
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo importado", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.ImportacaoExterna, Guid.CreateVersion7(), original.Identidade.UnidadeAdministradora!,
            original.Localidade!, IdentificadoresDeTeste.Novo());
        processo.DefinirCronogramaFases(original.CronogramaFases, []).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Inscricao, processo.CronogramaFases.Single().Id, null,
            FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
        DependenciasDosHandlersQueCongelam dependencias = DependenciasDosHandlersQueCongelam.Para(processo);
        (Result resultado, _) = await dependencias.Servicos.PublicarAsync(processo.Id);
        return resultado;
    }

    public void DeclararRetiradaSemAmpla()
    {
        FaseCronograma fase = AcrescentarFase(false);
        _cenario.Processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, fase.Id, null,
            FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), null, ConsequenciaDoDescumprimento.RetiraAModalidade).IsSuccess.Should().BeTrue();
        DefinirOfertaSemAmpla();
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaFase(fase.Id).NoFormulario(PapelDoFormularioDeTeste.Habilitacao)
            .Condicional([CondicaoGatilho.Criar(0, "MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement("LB_PPI")).Value!]).Criar().Value!;
        Result definido = _cenario.Processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
    }

    private void DefinirOfertaSemAmpla()
    {
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(
            "LB_PPI", NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal), 10).Value!;
        ConfiguracaoDistribuicaoVagas oferta = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 10,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(),
            Modalidades = [modalidade],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        _cenario.Processo.DefinirDistribuicaoVagas([oferta], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }

    public void DeclararFormularioNaFaseDeIsencao(bool obrigatorio)
    {
        FaseCronograma fase = AcrescentarFase(true);
        _cenario.Processo.DefinirFormulario(new(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.IsencaoTaxa), fase.Id, obrigatorio), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa)).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
    }

    private FaseCronograma AcrescentarFase(bool isencao)
    {
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("isencao").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "ISENCAO", OrigemDataFase.NoEdital, agrupaEtapas: false,
                permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: isencao),
            new DecisoesDeCronogramaDaFase(2, Inicio: new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
                Fim: new(2026, 2, 10, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;
        _cenario.Processo.DefinirCronogramaFases([fase, .. _cenario.Processo.CronogramaFases], []).IsSuccess.Should().BeTrue();
        return fase;
    }

    public void DeclararPrazo(int defeito)
    {
        FaseCronograma fase = _cenario.Processo.CronogramaFases.Single(f => f.ColetaInscricao);
        DateTimeOffset inicio = fase.Inicio!.Value;
        DateTimeOffset fim = fase.Fim!.Value;
        _cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.DeclararPrazoDeEnvio(defeito switch
        {
            1 => new(inicio.AddHours(-1), fim),
            2 => new(inicio, fim.AddHours(1)),
            3 => new(fim, inicio),
            _ => new(inicio, fim.AddHours(-1)),
        });
    }

    public void DeclararConsequenciaNaInscricao() =>
        _cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!
            .DeclararConsequenciaDaFaltaDeEnvio(ConsequenciaDoDescumprimento.EliminaDoProcesso);

    public void DeclararConsequenciaNaIsencao() => _cenario.Processo.DefinirFormulario(
        PapelDoFormularioDeTeste.IsencaoTaxa, null, null, FormularioDeTeste.Paginas(), null, ConsequenciaDoDescumprimento.EliminaDoProcesso)
        .IsSuccess.Should().BeTrue();

    public void DeclararConsequenciaNaHabilitacao(ConsequenciaDoDescumprimento consequencia)
    {
        FormularioDeTeste.GarantirFormulario(_cenario.Processo, PapelDoFormularioDeTeste.Habilitacao);
        _cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararConsequenciaDaFaltaDeEnvio(consequencia);
    }

    public void AlterarCatalogo(bool formaIncoerente)
    {
        DadoCandidatoView dado = DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        dado = formaIncoerente ? dado with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao) }
            : dado with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "REGRA_DE_CALCULO:TEM_RENDA" };
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[dado]));
        _cenario.Servicos.ComCatalogoDeDados(catalogo);
    }

    public void AlterarDominioCitadoPeloGrupo()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!)]).Value!;
        DadoColetado[] itens = [.. _cenario.Processo.DadosColetados];
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", itens.Max(static f => f.Ordem) + 1)
            .NaSecao(FormularioDeTeste.Secao).ComOcorrencias(0, 10).ExibidoQuando(predicado)
            .ComCampos(DadoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA", 0).ComRotulo("Menor sob guarda").Construir()).Construir();
        Result definido = _cenario.Processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, itens, [grupo]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
        ConfigurarCatalogoDoGrupo();
    }

    private void ConfigurarCatalogoDoGrupo()
    {
        DadoCandidatoView vivo = DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        DadoCandidatoView membro = vivo with { Codigo = "MENOR_SOB_GUARDA", Binding = "CAMPO_FORMULARIO:MENOR_SOB_GUARDA", Escopo = CodigoComRotulo<EscopoDado>.De(EscopoDado.MembroGrupo) };
        IReadOnlyList<DadoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Com([vivo, membro]).Select(static f => f.Codigo != "COR_RACA" ? f : f with
        { ValoresDominio = [.. f.ValoresDominio!.Where(static v => v != "PRETA")], ValoresDominioDeclarados = [.. f.ValoresDominioDeclarados!.Where(static v => v.Codigo != "PRETA")] })];
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(catalogo);
        _cenario.Servicos.ComCatalogoDeDados(leitor);
    }

    public async Task<Result> CongelarAsync()
    {
        (Result resultado, _) = await _cenario.ExecutarAsync();
        return resultado;
    }

    public void TornarDadoCitadoIntegracao()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!)]).Value!;
        DadoColetado item = DadoColetadoDeTeste.Como(_cenario.Processo.DadosColetados.Single(f => f.DadoCodigo == DadoCitadoDeTeste.Dado))
            .ExibidoQuando(predicado).Construir();
        _cenario.Processo.DefinirItens([.. _cenario.Processo.DadosColetados.Where(f => f.DadoCodigo != item.DadoCodigo), item]).IsSuccess.Should().BeTrue();
        DadoCandidatoView vivo = DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com([vivo, DadoCitadoDeTeste.DadoNovoDoCatalogo(vivo)]);
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. dados.Select(static f => f.Codigo == "COR_RACA"
            ? f with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Integracao) } : f)]);
        _cenario.Servicos.ComCatalogoDeDados(leitor);
    }

    public void RetirarValoresDoCatalogo()
    {
        DadoCandidatoView vivo = DadoCitadoDeTeste.DadoDoCatalogo(Unifesspa.UniPlus.Regras.Enums.TipoDoDado.SimOuNao, "PESSOAL");
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com([vivo, DadoCitadoDeTeste.DadoNovoDoCatalogo(vivo)]);
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. dados.Select(static f => f.Codigo == "COR_RACA"
            ? f with { ValoresDominio = null, ValoresDominioDeclarados = null } : f)]);
        _cenario.Servicos.ComCatalogoDeDados(leitor);
    }
}
