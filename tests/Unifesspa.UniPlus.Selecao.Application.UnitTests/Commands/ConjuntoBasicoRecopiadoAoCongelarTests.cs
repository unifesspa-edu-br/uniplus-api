namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O conjunto básico que o congelamento recopia: itens, ordem e rótulos vêm do código, o item que já existe é atualizado no próprio
/// registro, o que o código retirou sai, e o dado já coletado de um item retirado recusa a operação.
/// </summary>
public sealed class ConjuntoBasicoRecopiadoAoCongelarTests
{
    private const string Retirado = "DADO_RETIRADO_DO_CONJUNTO";

    private static ProcessoSeletivo ProcessoComConjuntoAntigo(params DadoColetado[] doAutor)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        DadoColetado[] antigos = [.. FormularioDeTeste.DadosBasicosDeAntesDosDadosDeGenero(), .. doAutor];
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, antigos).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static DadoColetado RetiradoNaSecaoDosDadosBasicos() =>
        DadoColetadoDeTeste.Coletando(Retirado, ConjuntoBasicoDaInscricao.Itens.Count)
            .ComRotulo("Dado que o código retirou")
            .NaSecao(ConjuntoBasicoDaInscricao.CodigoDaSecao)
            .Construir();

    private static ConjuntoBasicoReconferido Conferir(
        ProcessoSeletivo processo, IReadOnlyList<DadoCandidatoView> dados, IReadOnlySet<string>? jaColetados = null) =>
        ReconferenciaDoConjuntoBasico.Reconferir(processo, ContextoDoCatalogo.De(processo, dados), jaColetados);

    private static void Aplicar(ProcessoSeletivo processo, ConjuntoBasicoReconferido conferido)
    {
        ProtecaoVigenteDasExigencias protecao = new(new Dictionary<string, ClassificacaoDeProtecao>(),
            new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
        processo.RecopiarAoCongelar(new(new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(),
            new Dictionary<Guid, UnidadeResponsavelSnapshot>(), protecao, MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>(), conferido.Conjunto))
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Depois da recópia, os itens do conjunto ficam na ordem e com os rótulos do código")]
    public void Recopia_ItensDoConjunto_FicamNaOrdemEComOsRotulosDoCodigo()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();

        Aplicar(processo, Conferir(processo, CatalogoDoConjuntoBasico.Dados));

        DadoColetado[] doConjunto = [.. processo.DadosColetados.Where(static i => ConjuntoBasicoDaInscricao.Dados.Contains(i.DadoCodigo)).OrderBy(static i => i.Ordem)];
        doConjunto.Select(static i => i.DadoCodigo).Should().Equal(ConjuntoBasicoDaInscricao.Itens.Select(static i => i.DadoCodigo));
        doConjunto.Select(static i => i.Rotulo).Should().Equal(ConjuntoBasicoDaInscricao.Itens.Select(static i => i.Apresentacao!.Rotulo));
    }

    [Fact(DisplayName = "O item que o código retirou do conjunto e nunca foi coletado sai sem recusa")]
    public void Recopia_ItemRetiradoNuncaColetado_Sai()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo(RetiradoNaSecaoDosDadosBasicos());

        ConjuntoBasicoReconferido conferido = Conferir(processo, CatalogoDoConjuntoBasico.Dados);
        conferido.Recusas.Should().BeEmpty();
        Aplicar(processo, conferido);

        processo.DadosColetados.Select(static i => i.DadoCodigo).Should().NotContain(Retirado);
    }

    [Fact(DisplayName = "O item que o código retirou e que já foi coletado recusa com o código e a mensagem de dado já coletado removido")]
    public void Recopia_ItemRetiradoJaColetado_RecusaComAPendenciaExistente()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo(RetiradoNaSecaoDosDadosBasicos());

        ConjuntoBasicoReconferido conferido = Conferir(processo, CatalogoDoConjuntoBasico.Dados, new HashSet<string> { Retirado });

        conferido.Recusas.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.DadoJaColetadoRemovido);
        conferido.Recusas[0].Error.Message.Should().Contain(Retirado);
    }

    [Fact]
    public void Recopia_CodigoDoItemNovoColideComCalculo_RecusaSemAlterarOProcesso()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("SEXO_CIVIL",
            [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        DadoColetado[] antes = [.. processo.DadosColetados];
        ConjuntoBasicoReconferido conferido = Conferir(processo, CatalogoDoConjuntoBasico.Dados);
        conferido.Recusas.Should().Contain(erro => erro.Error.Code == ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado);
        processo.DadosColetados.Should().Equal(antes, ReferenceEquals);
    }

    [Fact(DisplayName = "O item do autor mantém o registro e o Id e só muda de ordem quando a ordem do conjunto o empurra")]
    public void Recopia_ItemDoAutor_MantemRegistroEIdEOrdemUnica()
    {
        DadoColetado doAutor = DadoColetadoDeTeste.Coletando("BAIXA_RENDA", ConjuntoBasicoDaInscricao.Itens.Count - 3)
            .ComRotulo("Baixa renda").NaSecao(FormularioDeTeste.Secao).Construir();
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo(doAutor);
        DadoColetado gravado = processo.DadosColetados.Single(static i => i.DadoCodigo == "BAIXA_RENDA");
        Guid id = gravado.Id;

        Aplicar(processo, Conferir(processo, CatalogoDoConjuntoBasico.Dados));

        processo.DadosColetados.Single(static i => i.DadoCodigo == "BAIXA_RENDA").Should().BeSameAs(gravado);
        gravado.Id.Should().Be(id);
        processo.DadosColetados.Select(static i => i.Ordem).Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "O dado do conjunto que falta no cadastro recusa só pelo cadastro e devolve os itens que a recópia trocaria")]
    public void Recopia_DadoSemCadastro_RecusaSoPeloCadastro()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        DadoCandidatoView[] semOCadastro = [.. CatalogoDoConjuntoBasico.Dados.Where(static d => d.Codigo != "SEXO_CIVIL")];

        ConjuntoBasicoReconferido conferido = Conferir(processo, semOCadastro);

        conferido.Recusas.Should().NotBeEmpty();
        conferido.Recusas.Select(static r => r.Error.Code).Should().OnlyContain(static c => !c.Contains("Pagina", StringComparison.Ordinal));
        conferido.Substituidos.Should().NotBeEmpty();
        conferido.Conjunto.Should().BeNull();
    }

    [Fact(DisplayName = "A recusa de cadastro do item que entra aponta a lista de itens do formulário do conjunto, mesmo que outro formulário já colete o dado")]
    public void DadoQueEntraColetadoEmOutroFormulario_RecusaApontaAListaDoFormularioDoConjunto()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        DadoColetado emOutroFormulario = DadoColetadoDeTeste.Como(FormularioDeTeste.DadosBasicos().Single(static i => i.DadoCodigo == "SEXO_CIVIL"))
            .NaOrdem(0).NaSecao(FormularioDeTeste.Secao).Construir();
        processo.DefinirItens([emOutroFormulario], PapelDoFormularioDeTeste.IsencaoTaxa).IsSuccess.Should().BeTrue();
        int posicao = processo.Formularios.Index().First(f => f.Item.Id == processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id).Index;
        DadoCandidatoView[] semOCadastro = [.. CatalogoDoConjuntoBasico.Dados.Where(static d => d.Codigo != "SEXO_CIVIL")];

        ConjuntoBasicoReconferido conferido = Conferir(processo, semOCadastro);

        conferido.Recusas.Should().NotBeEmpty().And.OnlyContain(erro => erro.Field == $"formularios[{posicao}].itens");
    }
}
