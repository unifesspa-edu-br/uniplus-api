namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdentificadoresNaReconferenciaDasCopiasTests
{
    [Theory]
    [InlineData(true, PredicadoDnfErrorCodes.OperadorIncompativelComDominio)]
    [InlineData(false, PredicadoDnfErrorCodes.ValorIncompativelComTipo)]
    public void Conferir_PredicadoIncompativel_IdentificaFormulario(bool operadorInvalido, string codigo)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        FatoColetado fonte = FatoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        FatoColetado item = FatoColetadoDeTeste.Coletando(FatoCitadoDeTeste.Fato, 1).ExibidoQuando(Predicado(operadorInvalido)).Construir();
        processo.DefinirItens([fonte, item]).IsSuccess.Should().BeTrue();
        Result resultado = ReconferenciaDeTeste.Aplicar(processo,
            CatalogoDoConjuntoBasico.Com([FatoCitadoDeTeste.FatoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL")]), null);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(resultado.Errors, processo.Declaracao()).Single(c => c.Error.Code == codigo);
        recusa.Field.Should().Be("formularios[0].itens[35].precondicao");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    private static PredicadoDnf Predicado(bool operadorInvalido) => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("COR_RACA", operadorInvalido ? Operador.MaiorIgual : Operador.Igual,
            operadorInvalido ? JsonSerializer.SerializeToElement("PRETA") : JsonSerializer.SerializeToElement(42)).Value!)]).Value!;

    [Theory]
    [InlineData(true, FatoColetadoErrorCodes.ClassificacaoProtecaoInvalida, "classificacaoProtecao")]
    [InlineData(false, FatoColetadoErrorCodes.ComponenteExibicaoInvalido, "componenteExibicao")]
    public void Conferir_CopiaComVocabularioInvalido_IdentificaFormulario(bool classificacao, string codigo, string campo)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        CopiaDoItemNoCatalogo copia = VocabularioDeFatos.CopiaNoCatalogo(CatalogoDoConjuntoBasico.Fatos.Single(f => f.Codigo == "CPF"));
        copia = classificacao ? copia with { ClassificacaoProtecao = "INVALIDO" } : copia with { ComponenteExibicao = "INVALIDO" };
        RecusaDaCopiaDoItem erro = RegrasDaColeta.ConferirCopiasDoCatalogo(processo.Declaracao(),
            new Dictionary<string, CopiaDoItemNoCatalogo> { ["CPF"] = copia }, new HashSet<string>()).Single(r => r.Erro.Error.Code == codigo);
        string caminho = ItensDoFormularioNoDocumento.De(processo).SelectMany(f => f.Itens).Single(i => ReferenceEquals(i.Item, erro.Item)).Caminho;
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar([erro.Erro.NoCaminhoDe(caminho)], processo.Declaracao()).Single();
        recusa.Field.Should().Be($"{caminho}.{campo}");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public void Conferir_PredicadoComFatoForaDoVocabulario_IdentificaFormulario()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        FatoColetado fonte = FatoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        FatoColetado item = FatoColetadoDeTeste.Coletando(FatoCitadoDeTeste.Fato, 1).ExibidoQuando(Predicado(false)).Construir();
        processo.DefinirItens([fonte, item]).IsSuccess.Should().BeTrue();
        IReadOnlyList<FatoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Com([FatoCitadoDeTeste.FatoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL")])
            .Select(f => f.Codigo == "COR_RACA" ? f with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Texto) } : f)];
        Result resultado = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(resultado.Errors, processo.Declaracao()).Single(c => c.Error.Code == PredicadoDnfErrorCodes.FatoDesconhecido);
        recusa.Field.Should().Be("formularios[0].itens[35].precondicao");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public void Conferir_CitacaoDeAtributoDoCandidato_IdentificaFormulario()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoFato.Criar("TEM_FILHOS", [RegraDerivacaoConfigurada.Criar(0, "SIM", null).Value!]).Value!]).IsSuccess.Should().BeTrue();
        FatoColetado fonte = FatoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar("TEM_FILHOS", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        FatoColetado item = FatoColetadoDeTeste.Coletando(FatoCitadoDeTeste.Fato, 1).ExibidoQuando(predicado).Construir();
        processo.DefinirItens([fonte, item]).IsSuccess.Should().BeTrue();
        FatoCandidatoView fato = FatoCitadoDeTeste.FatoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        IReadOnlyList<FatoCandidatoView> catalogo = CatalogoDoConjuntoBasico.Com([fato, fato with { Codigo = "TEM_FILHOS", Binding = "ATRIBUTO_CANDIDATO:FAIXA_ETARIA" }]);
        Result resultado = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(resultado.Errors, processo.Declaracao()).Single(c => c.Error.Code == GrafoFormularioErrorCodes.CitaAtributoDoCandidato);
        recusa.Field.Should().Be("formularios[0].itens[35]");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public void Conferir_UfDoMunicipioInvalida_IdentificaFormulario()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        IReadOnlyList<FatoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Fatos.Select(static f => f.Codigo == "NATURALIDADE_UF"
            ? f with { FonteValores = CodigoComRotulo<FonteValoresFato>.De(FonteValoresFato.OpcoesDoProcesso) } : f)];
        Result resultado = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(resultado.Errors, processo.Declaracao())
            .Single(c => c.Error.Code == ItemFormularioErrorCodes.UfDoMunicipioInvalida);
        recusa.Field.Should().StartWith("formularios[0].itens[").And.EndWith(".restricoes[0].fatos");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public void Conferir_FormatoDaCopiaIncoerente_IdentificaFormulario()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        IReadOnlyList<FatoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Fatos.Select(static f => f.Codigo == "CPF" ? f with { Formato = null } : f)];
        Result resultado = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(resultado.Errors, processo.Declaracao())
            .Single(c => c.Error.Code == ItemFormularioErrorCodes.FormatoIncoerente);
        recusa.Field.Should().StartWith("formularios[0].itens[").And.EndWith(".formato");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }
}
