namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A ordem das recusas da recópia do conjunto básico: o cadastro do item que entra corta a seção e a estrutura final, a cópia velha de
/// item básico não é conferida, as unidades das fases sempre rodam, e o formulário já igual ao código não recusa por item.
/// </summary>
public sealed class OrdemDasRecusasDaRecopiaDoConjuntoBasicoTests
{
    private const string DadoQueEntra = "SEXO_CIVIL";

    private static ProcessoSeletivo ProcessoComConjuntoAntigo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, [.. FormularioDeTeste.DadosBasicosDeAntesDosDadosDeGenero()])
            .IsSuccess.Should().BeTrue();

        return processo;
    }

    private static CatalogoVivo Catalogo(IEnumerable<DadoCandidatoView> dados)
    {
        IReadOnlyList<DadoCandidatoView> lista = [.. dados];

        return new CatalogoVivo(
            lista, lista.ToDictionary(static d => d.Codigo, StringComparer.Ordinal), DadosDeModalidadeDeTeste.DoCatalogo,
            new Dictionary<string, string>(), new Dictionary<Guid, TipoDocumentoView>(), [], new Dictionary<Guid, string>());
    }

    private static IEnumerable<DadoCandidatoView> SemODadoQueEntra() => CatalogoDoConjuntoBasico.Dados.Where(static d => d.Codigo != DadoQueEntra);

    private static DadoCandidatoView ComODominioTrocado(DadoCandidatoView dado) =>
        dado with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Data) };

    [Fact(DisplayName = "O dado que entra sem cadastro recusa só pelo cadastro: a seção e a estrutura final não são conferidas")]
    public void DadoQueEntraSemCadastro_RecusaSoPeloCadastro()
    {
        Result<CopiasConferidas> conferido = ReconferenciaDosItensAoCongelar.Conferir(ProcessoComConjuntoAntigo(), Catalogo(SemODadoQueEntra()), null);

        conferido.IsFailure.Should().BeTrue();
        conferido.Errors.Should().OnlyContain(static erro => erro.Origem == DadoQueEntra);
    }

    [Fact(DisplayName = "Com a recusa de cadastro, a cópia velha de item básico que já está no formulário não é conferida")]
    public void RecusaDeCadastro_NaoConferaACopiaVelhaDeItemBasico()
    {
        IEnumerable<DadoCandidatoView> catalogo = SemODadoQueEntra().Select(static d => d.Codigo == "NOME_PAI" ? ComODominioTrocado(d) : d);

        Result<CopiasConferidas> conferido = ReconferenciaDosItensAoCongelar.Conferir(ProcessoComConjuntoAntigo(), Catalogo(catalogo), null);

        conferido.Errors.Should().NotBeEmpty().And.NotContain(static erro => erro.Error.Message.Contains("'NOME_PAI'", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A unidade excluída da fase é recusada no mesmo lote da recusa de cadastro do conjunto básico")]
    public async Task UnidadeExcluida_SaiNoMesmoLoteDaRecusaDeCadastro()
    {
        RecopiaAoCongelar servico = new ServicosDoCongelamentoDeTeste().ComUnidades(ResolvedorDeUnidadeDeTeste.Com()).Recopia();

        Result<RecopiadoAoCongelar> recopia = await servico.RecopiarAsync(
            ProcessoComConjuntoAntigo(), Catalogo(SemODadoQueEntra()), new PrimeiraPublicacao(), MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);

        string[] codigos = [.. recopia.Errors.Select(static erro => erro.Error.Code)];
        codigos.Should().Contain("FaseCronograma.UnidadeResponsavelNaoEncontrada");
        recopia.Errors.Should().Contain(static erro => erro.Origem == DadoQueEntra);
    }

    [Fact(DisplayName = "O conjunto que a conferência devolve chega ao agregado: a recópia pela publicação acrescenta os dados que faltavam")]
    public async Task RecopiaAoCongelar_ConjuntoAntigo_AcrescentaOsDadosQueFaltavam()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        processo.DadosColetados.Select(static i => i.DadoCodigo).Should().NotContain(DadoQueEntra);
        RecopiaAoCongelar servico = new ServicosDoCongelamentoDeTeste().Recopia();

        Result<RecopiadoAoCongelar> recopia = await servico.RecopiarAsync(
            processo, Catalogo(CatalogoDoConjuntoBasico.Dados), new PrimeiraPublicacao(), MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);

        recopia.IsSuccess.Should().BeTrue(recopia.Error?.Message);
        processo.DadosColetados.Select(static i => i.DadoCodigo).Should().Contain(DadoQueEntra);
        processo.DomainEvents.Should().BeEmpty("a recópia não gera evento: só a emissão da versão gera");
    }

    [Fact(DisplayName = "O formulário já igual ao código não recusa por item e não muda: a recusa dos itens só vale com o plano que muda algo")]
    public void FormularioIgualAoCodigo_RecusaDeItemFicaDescartada()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        DadoColetado[] antes = [.. processo.DadosColetados];
        IEnumerable<DadoCandidatoView> catalogo = CatalogoDoConjuntoBasico.Dados.Select(static d => d.Codigo == "NOME_PAI" ? ComODominioTrocado(d) : d);

        ConjuntoBasicoReconferido conferido = ReconferenciaDoConjuntoBasico.Reconferir(processo, ContextoDoCatalogo.De(processo, [.. catalogo]), null);

        conferido.Conjunto.Should().BeNull();
        conferido.Recusas.Should().BeEmpty();
        processo.DadosColetados.Should().Equal(antes, ReferenceEquals);
    }

    [Fact(DisplayName = "O item básico mantido e já coletado conserva a proteção e o formato quando o catálogo muda, e o ainda não coletado os recebe")]
    public void ItemBasicoMantidoJaColetado_ConservaOsEixosProtegidos()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        DadoColetado coletado = processo.DadosColetados.Single(static i => i.DadoCodigo == "NOME_PAI");
        DadoColetado naoColetado = processo.DadosColetados.Single(static i => i.DadoCodigo == "NOME_MAE");
        (string protecao, string? formato) = (coletado.ClassificacaoProtecao, coletado.Formato);
        string protecaoDoNaoColetado = naoColetado.ClassificacaoProtecao;
        IEnumerable<DadoCandidatoView> catalogo = CatalogoComProtecaoAlterada();

        Result<CopiasConferidas> copias = ReconferenciaDosItensAoCongelar.Conferir(processo, Catalogo(catalogo), new HashSet<string> { "NOME_PAI" });
        copias.IsSuccess.Should().BeTrue(copias.Error?.Message);
        AplicarCopiasAoCongelar(processo, copias.Value!);

        coletado.ClassificacaoProtecao.Should().Be(protecao);
        coletado.Formato.Should().Be(formato);
        naoColetado.ClassificacaoProtecao.Should().Be("IDENTIFICADOR").And.NotBe(protecaoDoNaoColetado);
    }

    private static IEnumerable<DadoCandidatoView> CatalogoComProtecaoAlterada() =>
        CatalogoDoConjuntoBasico.Dados.Select(static d => d.Codigo is "NOME_PAI" or "NOME_MAE"
            ? d with { ClassificacaoProtecao = CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("IDENTIFICADOR")) }
            : d);

    private static void AplicarCopiasAoCongelar(ProcessoSeletivo processo, CopiasConferidas copias)
    {
        processo.RecopiarAoCongelar(new(copias.Copias, copias.DadosJaColetados, new Dictionary<Guid, UnidadeResponsavelSnapshot>(),
            ProtecaoVazia(), MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>(), copias.ConjuntoBasico)).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "Com parte do formulário que guarda o conjunto, ou da lista de formulários, recusada na leitura, o conjunto não é reconferido")]
    [InlineData("formularios[0].itens")]
    [InlineData("formularios[0].paginas")]
    [InlineData("formularios[0].grupos")]
    [InlineData("formularios[0].termos")]
    [InlineData("formularios")]
    public void ParteRecusadaNaLeitura_NaoReconfereOConjunto(string campoRecusado)
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        ConfiguracaoDeclarada conferida = processo.Declaracao().ComOrigemDoDocumento(processo.Declaracao().Origem
            .ComParteRecusadaNaIdentificacao(campoRecusado, new DomainError("DadoColetado.DadoDuplicado", "Repetido.")));

        ConjuntoBasicoReconferido conferido = ReconferenciaDoConjuntoBasico.Reconferir(
            processo, ContextoDoCatalogo.De(processo, [.. CatalogoDoConjuntoBasico.Dados]), null, conferida);

        conferido.Conjunto.Should().BeNull();
        conferido.Recusas.Should().BeEmpty();
        conferido.Substituidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem recusa da leitura, o dado básico que outro formulário do autor coleta recusa a estrutura final como dado repetido")]
    public void SemRecusaDaLeitura_DadoBasicoDeOutroFormulario_RecusaComoRepetido()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.IsencaoTaxa, null, null, FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.IsencaoTaxa, [DadoColetadoDeTeste.Coletando(DadoQueEntra, 0).ComRotulo("Sexo").Construir()])
            .IsSuccess.Should().BeTrue();

        ConjuntoBasicoReconferido conferido = ReconferenciaDoConjuntoBasico.Reconferir(
            processo, ContextoDoCatalogo.De(processo, [.. CatalogoDoConjuntoBasico.Dados]), null, processo.Declaracao());

        conferido.Recusas.Should().Contain(static erro => erro.Error.Code == "DadoColetado.DadoDuplicado"
            && erro.Error.Message.Contains("é dos dados básicos do candidato", StringComparison.Ordinal));
    }

    private static ProtecaoVigenteDasExigencias ProtecaoVazia() => new(
        new Dictionary<string, ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
}
