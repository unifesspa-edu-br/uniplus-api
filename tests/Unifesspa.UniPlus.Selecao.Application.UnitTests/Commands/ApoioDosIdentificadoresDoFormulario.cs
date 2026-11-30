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
        }, new FatosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        _cenario.Processo.DefinirDistribuicaoVagas([oferta], FatosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }

    public void DeclararFormularioNaFaseDeIsencao(bool obrigatorio)
    {
        FaseCronograma fase = AcrescentarFase(true);
        _cenario.Processo.DefinirFormulario(new(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.IsencaoTaxa), fase.Id, obrigatorio),
            null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa)).IsSuccess.Should().BeTrue();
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
        FatoCandidatoView fato = FatoCitadoDeTeste.FatoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        fato = formaIncoerente ? fato with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao) }
            : fato with { Origem = CodigoComRotulo<OrigemFato>.De(OrigemFato.Calculado), Binding = "REGRA_DE_CALCULO:TEM_RENDA" };
        IFatoCandidatoReader catalogo = Substitute.For<IFatoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<FatoCandidatoView>)[fato]));
        _cenario.Servicos.ComCatalogoDeFatos(catalogo);
    }

    public void AlterarDominioCitadoPeloGrupo()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!)]).Value!;
        FatoColetado[] itens = [.. _cenario.Processo.FatosColetados];
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", itens.Max(static f => f.Ordem) + 1)
            .NaSecao(FormularioDeTeste.Secao).ComOcorrencias(0, 10).ExibidoQuando(predicado)
            .ComCampos(FatoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA", 0).ComRotulo("Menor sob guarda").Construir()).Construir();
        Result definido = _cenario.Processo.DefinirFatosColetados(PapelDoFormularioDeTeste.Inscricao, itens, [grupo]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
        ConfigurarCatalogoDoGrupo();
    }

    private void ConfigurarCatalogoDoGrupo()
    {
        FatoCandidatoView vivo = FatoCitadoDeTeste.FatoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        FatoCandidatoView membro = vivo with { Codigo = "MENOR_SOB_GUARDA", Binding = "CAMPO_FORMULARIO:MENOR_SOB_GUARDA", Escopo = CodigoComRotulo<EscopoFato>.De(EscopoFato.MembroGrupo) };
        IReadOnlyList<FatoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Com([vivo, membro]).Select(static f => f.Codigo != "COR_RACA" ? f : f with
        { ValoresDominio = [.. f.ValoresDominio!.Where(static v => v != "PRETA")], ValoresDominioDeclarados = [.. f.ValoresDominioDeclarados!.Where(static v => v.Codigo != "PRETA")] })];
        IFatoCandidatoReader leitor = Substitute.For<IFatoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(catalogo);
        _cenario.Servicos.ComCatalogoDeFatos(leitor);
    }

    public async Task<Result> CongelarAsync()
    {
        (Result resultado, _) = await _cenario.ExecutarAsync();
        return resultado;
    }

    public void TornarFatoCitadoIntegracao()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!)]).Value!;
        FatoColetado item = FatoColetadoDeTeste.Como(_cenario.Processo.FatosColetados.Single(f => f.FatoCodigo == FatoCitadoDeTeste.Fato))
            .ExibidoQuando(predicado).Construir();
        _cenario.Processo.DefinirItens([.. _cenario.Processo.FatosColetados.Where(f => f.FatoCodigo != item.FatoCodigo), item]).IsSuccess.Should().BeTrue();
        FatoCandidatoView vivo = FatoCitadoDeTeste.FatoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        IReadOnlyList<FatoCandidatoView> fatos = CatalogoDoConjuntoBasico.Com([vivo, FatoCitadoDeTeste.FatoNovoDoCatalogo(vivo)]);
        IFatoCandidatoReader leitor = Substitute.For<IFatoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. fatos.Select(static f => f.Codigo == "COR_RACA"
            ? f with { Origem = CodigoComRotulo<OrigemFato>.De(OrigemFato.Integracao) } : f)]);
        _cenario.Servicos.ComCatalogoDeFatos(leitor);
    }

    public void RetirarValoresDoCatalogo()
    {
        FatoCandidatoView vivo = FatoCitadoDeTeste.FatoDoCatalogo(Unifesspa.UniPlus.Regras.Enums.TipoDoDado.SimOuNao, "PESSOAL");
        IReadOnlyList<FatoCandidatoView> fatos = CatalogoDoConjuntoBasico.Com([vivo, FatoCitadoDeTeste.FatoNovoDoCatalogo(vivo)]);
        IFatoCandidatoReader leitor = Substitute.For<IFatoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. fatos.Select(static f => f.Codigo == "COR_RACA"
            ? f with { ValoresDominio = null, ValoresDominioDeclarados = null } : f)]);
        _cenario.Servicos.ComCatalogoDeFatos(leitor);
    }
}
