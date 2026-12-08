namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que a regra de aplicabilidade da modalidade pode citar no catálogo de dados (ADR-0144): dado
/// citável e ativo, conhecido até a inscrição, com operador e valor do domínio dele, e sem depender
/// da própria modalidade.
/// </summary>
public sealed class ConferenciaDaRegraDeAplicabilidadeTests
{
    private const string Finalidade = "Enquadramento na reserva de vagas.";
    private const HipoteseLegalTratamento Hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;

    [Fact(DisplayName = "Regra que cita dado citável, ativo e conhecido na inscrição é aceita")]
    public void Conferir_RegraValida_Aceita() =>
        ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("PCD", true)), vigente: null, Catalogo(Declarado("PCD")))
            .Should().BeEmpty();

    [Fact(DisplayName = "Texto não entra na regra de aplicabilidade")]
    public void Conferir_CitaTexto_Recusa()
    {
        DadoCandidato nome = Declarado("NOME", TipoDoDado.Texto, formato: FormatoTexto.NomePessoa);

        Codigos(ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("NOME", "MARIA")), vigente: null, Catalogo(nome)))
            .Should().Equal(ModalidadeErrorCodes.RegraCitaDadoNaoCitavel);
    }

    [Fact]
    public void Conferir_DadoNaoCitavel_NaoRepeteCodigo()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", TipoDoDado.Texto, formato: FormatoTexto.NomePessoa);
        FieldError erro = ConferenciaDaRegraDeAplicabilidade.Conferir(
            Quando(("DADO_DE_TESTE", "valor")), vigente: null, Catalogo(dado)).Single();

        erro.Field.Should().Be("regraDeAplicabilidade[0][0].dado");
        erro.Error.Code.Should().Be(ModalidadeErrorCodes.RegraCitaDadoNaoCitavel);
        erro.Error.Message.Should().Be("O dado não pode ser citado em regra: texto, data, endereço, dado de membro de grupo e categórico sem valores não entram em predicado.");
        erro.Origem.Should().Be("DADO_DE_TESTE");
    }

    [Fact]
    public void Conferir_DadoDesativado_NaoRepeteCodigo()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE");
        dado.Desativar();
        FieldError erro = ConferenciaDaRegraDeAplicabilidade.Conferir(
            Quando(("DADO_DE_TESTE", true)), vigente: null, Catalogo(dado)).Single();

        erro.Field.Should().Be("regraDeAplicabilidade[0][0].dado");
        erro.Error.Code.Should().Be(ModalidadeErrorCodes.RegraCitaDadoDesativado);
        erro.Error.Message.Should().Be("O dado está desativado e não aceita citação nova.");
        erro.Origem.Should().Be("DADO_DE_TESTE");
    }

    [Fact]
    public void Conferir_DadoPosteriorAInscricao_NaoRepeteCodigo()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", ponto: "RESULTADO_FINAL");
        FieldError erro = ConferenciaDaRegraDeAplicabilidade.Conferir(
            Quando(("DADO_DE_TESTE", true)), vigente: null, Catalogo(dado)).Single();

        erro.Field.Should().Be("regraDeAplicabilidade[0][0].dado");
        erro.Error.Code.Should().Be(ModalidadeErrorCodes.RegraCitaDadoPosteriorAInscricao);
        erro.Error.Message.Should().Be("O dado só é conhecido em RESULTADO_FINAL, que não antecede a inscrição, em que a modalidade se decide.");
        erro.Origem.Should().Be("DADO_DE_TESTE");
    }

    [Fact(DisplayName = "Dado desativado recusa citação nova e mantém a que a regra vigente já fazia")]
    public void Conferir_DadoDesativado_SoRecusaCitacaoNova()
    {
        DadoCandidato pcd = Declarado("PCD");
        pcd.Desativar();
        CatalogoDeDados catalogo = Catalogo(pcd);

        Codigos(ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("PCD", true)), vigente: null, catalogo))
            .Should().Equal(ModalidadeErrorCodes.RegraCitaDadoDesativado);
        ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("PCD", true)), vigente: Quando(("PCD", true)), catalogo)
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "Valor desativado recusa citação nova e mantém a que a regra vigente já fazia")]
    public void Conferir_ValorDesativado_SoRecusaCitacaoNova()
    {
        DadoCandidato corRaca = Declarado("COR_RACA", TipoDoDado.Opcao);
        corRaca.AdicionarValorDominio("PARDA", "Parda", 0, ativo: true);
        corRaca.DesativarValor("PARDA");
        CatalogoDeDados catalogo = Catalogo(corRaca);

        Codigos(ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("COR_RACA", "PARDA")), vigente: null, catalogo))
            .Should().Equal(ModalidadeErrorCodes.RegraCitaValorDesativado);
        ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("COR_RACA", "PARDA")), vigente: Quando(("COR_RACA", "PARDA")), catalogo)
            .Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ValorDesativado_NaoRepeteCodigos()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", TipoDoDado.Opcao);
        dado.AdicionarValorDominio("VALOR_DE_TESTE", "Valor", 0, ativo: true).IsSuccess.Should().BeTrue();
        dado.DesativarValor("VALOR_DE_TESTE").IsSuccess.Should().BeTrue();
        FieldError erro = ConferenciaDaRegraDeAplicabilidade.Conferir(
            Quando(("DADO_DE_TESTE", "VALOR_DE_TESTE")), vigente: null, Catalogo(dado)).Single();

        erro.Field.Should().Be("regraDeAplicabilidade[0][0].valor");
        erro.Error.Code.Should().Be(ModalidadeErrorCodes.RegraCitaValorDesativado);
        erro.Error.Message.Should().Be("O valor do dado está desativado e não aceita citação nova.");
        erro.Field.Should().NotContain("VALOR_DE_TESTE");
    }

    [Theory(DisplayName = "Só dado conhecido até a inscrição decide a modalidade; fase sem precedência até ela é recusada")]
    [InlineData("INSCRICAO", true)]
    [InlineData("SOLICITACAO_ISENCAO", true)]
    [InlineData("RESULTADO_FINAL", false)]
    [InlineData("HETEROIDENTIFICACAO", false)]
    public void Conferir_PontoResolucao(string ponto, bool aceita)
    {
        DadoCandidato aprovado = Declarado("APROVADO_NA_BANCA", ponto: ponto);
        PrecedenciaFase[] precedencias =
        [
            PrecedenciaFase.Criar("SOLICITACAO_ISENCAO", "INSCRICAO", permiteSobreposicao: false, []).Value!,
            PrecedenciaFase.Criar("INSCRICAO", "RESULTADO_FINAL", permiteSobreposicao: false, []).Value!,
        ];

        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.Conferir(
            Quando(("APROVADO_NA_BANCA", true)), vigente: null, new CatalogoDeDados([aprovado], precedencias));

        Codigos(erros).Should().Equal(aceita ? [] : [ModalidadeErrorCodes.RegraCitaDadoPosteriorAInscricao]);
    }

    [Fact(DisplayName = "Operador incompatível com o domínio do dado é recusado")]
    public void Conferir_OperadorIncompativel_Recusa()
    {
        PredicadoDnf regra = Predicado(CondicaoDnf.Criar(
            "PCD", Operador.MaiorIgual, JsonSerializer.SerializeToElement(1)).Value!);

        Codigos(ConferenciaDaRegraDeAplicabilidade.Conferir(regra, vigente: null, Catalogo(Declarado("PCD"))))
            .Should().Equal(PredicadoDnfErrorCodes.OperadorIncompativelComDominio);
    }

    [Fact(DisplayName = "Regra que cita a própria modalidade é recusada")]
    public void Conferir_CitaAModalidade_Recusa()
    {
        DadoCandidato modalidade = Modalidade();

        Codigos(ConferenciaDaRegraDeAplicabilidade.Conferir(
                Quando((ModalidadeDoCandidato.Dado, "AC")), vigente: null, Catalogo(modalidade)))
            .Should().Equal(ModalidadeErrorCodes.RegraDependeDaModalidade);
    }

    [Fact(DisplayName = "Regra que cita derivado cujas regras padrão chegam à modalidade é recusada")]
    public void Conferir_CitaDerivadoDaModalidade_Recusa()
    {
        DadoCandidato modalidade = Modalidade();
        DadoCandidato concorreNaAmpla = Derivado("CONCORRE_NA_AMPLA");
        CatalogoDeDados catalogo = Catalogo(modalidade, concorreNaAmpla);
        concorreNaAmpla.DefinirRegrasPadrao(
            [RegraDerivacao.CriarBooleana(Quando((ModalidadeDoCandidato.Dado, "AC")))], catalogo).IsSuccess.Should().BeTrue();

        Codigos(ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("CONCORRE_NA_AMPLA", true)), vigente: null, catalogo))
            .Should().Equal(ModalidadeErrorCodes.RegraDependeDaModalidade);
    }

    [Fact(DisplayName = "As recusas de condições distintas se acumulam no campo da regra")]
    public void Conferir_RecusasAcumuladas()
    {
        DadoCandidato pcd = Declarado("PCD");
        pcd.Desativar();
        DadoCandidato modalidade = Modalidade();

        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.Conferir(
            Quando(("PCD", true), (ModalidadeDoCandidato.Dado, "AC")), vigente: null, Catalogo(pcd, modalidade));

        erros.Select(static e => e.Field).Should().Equal("regraDeAplicabilidade[0][0].dado", "regraDeAplicabilidade");
        Codigos(erros).Should().BeEquivalentTo(
            [ModalidadeErrorCodes.RegraCitaDadoDesativado, ModalidadeErrorCodes.RegraDependeDaModalidade]);
    }

    [Fact]
    public void Conferir_DadoRepetidoEmDuasClausulas_RecusaCadaPosicao()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE");
        dado.Desativar();
        CondicaoDnf condicao = CondicaoDnf.Criar("DADO_DE_TESTE", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        PredicadoDnf regra = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao), (1, condicao), (1, condicao)]).Value!;
        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.Conferir(regra, null, Catalogo(dado));
        erros.Select(static e => e.Field).Should().Equal("regraDeAplicabilidade[0][0].dado", "regraDeAplicabilidade[1][0].dado", "regraDeAplicabilidade[1][1].dado");
        erros.Should().OnlyContain(static e => e.Error.Code == ModalidadeErrorCodes.RegraCitaDadoDesativado);
        ConferenciaDaRegraDeAplicabilidade.Conferir(regra, Quando(("DADO_DE_TESTE", true)), Catalogo(dado)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ValorRepetidoEmDuasCondicoes_RecusaCadaPosicao()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", TipoDoDado.Opcao);
        dado.AdicionarValorDominio("VALOR_DE_TESTE", "Valor", 0, ativo: true);
        dado.DesativarValor("VALOR_DE_TESTE");
        PredicadoDnf regra = Quando(("DADO_DE_TESTE", "VALOR_DE_TESTE"), ("DADO_DE_TESTE", "VALOR_DE_TESTE"));
        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.Conferir(regra, null, Catalogo(dado));
        erros.Select(static e => e.Field).Should().Equal("regraDeAplicabilidade[0][0].valor", "regraDeAplicabilidade[0][1].valor");
        erros.Should().OnlyContain(static e => e.Error.Code == ModalidadeErrorCodes.RegraCitaValorDesativado);
        erros.Should().AllSatisfy(static e => { e.Field.Should().NotContain("VALOR_DE_TESTE"); e.Error.Message.Should().NotContain("VALOR_DE_TESTE"); });
        ConferenciaDaRegraDeAplicabilidade.Conferir(regra, Quando(("DADO_DE_TESTE", "VALOR_DE_TESTE")), Catalogo(dado)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_RecusasDeFasesDistintas_PreservaOrdem()
    {
        DadoCandidato dado = Declarado("DADO", ponto: "RESULTADO_FINAL");
        dado.Desativar();
        DadoCandidato opcao = Declarado("OPCAO", TipoDoDado.Opcao);
        opcao.AdicionarValorDominio("INATIVO", "Inativo", 0, ativo: true);
        opcao.DesativarValor("INATIVO");
        PredicadoDnf regra = Quando(("DADO", true), ("DESCONHECIDO", true), ("OPCAO", "INATIVO"), (ModalidadeDoCandidato.Dado, "AC"));
        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.Conferir(regra, null, Catalogo(dado, opcao, Modalidade()));
        Codigos(erros).Should().Equal(ModalidadeErrorCodes.RegraCitaDadoDesativado, ModalidadeErrorCodes.RegraCitaDadoPosteriorAInscricao,
            "PredicadoDnf.DadoDesconhecido", ModalidadeErrorCodes.RegraCitaValorDesativado, ModalidadeErrorCodes.RegraDependeDaModalidade);
        erros.Select(static e => e.Field).Should().Equal("regraDeAplicabilidade[0][0].dado", "regraDeAplicabilidade[0][0].dado",
            "regraDeAplicabilidade[0][1].dado", "regraDeAplicabilidade[0][2].valor", "regraDeAplicabilidade");
    }

    [Fact]
    public void Conferir_ListaComValoresDesativados_RecusaUmaVez()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", TipoDoDado.Opcao);
        dado.AdicionarValorDominio("B", "B", 0, ativo: true);
        dado.AdicionarValorDominio("A", "A", 1, ativo: true);
        dado.DesativarValor("A");
        dado.DesativarValor("B");
        CondicaoDnf condicao = CondicaoDnf.Criar("DADO_DE_TESTE", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "B", "A", "B" })).Value!;
        FieldError erro = ConferenciaDaRegraDeAplicabilidade.Conferir(Predicado(condicao), null, Catalogo(dado)).Single();
        erro.Field.Should().Be("regraDeAplicabilidade[0][0].valor");
        erro.Error.Code.Should().Be(ModalidadeErrorCodes.RegraCitaValorDesativado);
        erro.Error.Message.Should().Be("O valor do dado está desativado e não aceita citação nova.");
        erro.Origem.Should().Be("DADO_DE_TESTE.A,B");
    }

    [Theory]
    [InlineData("DESCONHECIDO", Operador.Igual, true, "PredicadoDnf.DadoDesconhecido", "dado")]
    [InlineData("PCD", Operador.MaiorIgual, 1, PredicadoDnfErrorCodes.OperadorIncompativelComDominio, "operador")]
    [InlineData("PCD", Operador.Igual, "VALOR_DE_TESTE", PredicadoDnfErrorCodes.ValorIncompativelComTipo, "valor")]
    public void Conferir_PredicadoInvalido_ApontaCondicao(string dado, Operador operador, object valor, string codigo, string campo)
    {
        CondicaoDnf valida = CondicaoDnf.Criar("PCD", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        CondicaoDnf invalida = CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(valor)).Value!;
        PredicadoDnf regra = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, valida), (1, valida), (1, invalida)]).Value!;
        FieldError erro = ConferenciaDaRegraDeAplicabilidade.Conferir(regra, null, Catalogo(Declarado("PCD"))).Single();
        erro.Field.Should().Be($"regraDeAplicabilidade[1][1].{campo}");
        erro.Error.Code.Should().Be(codigo);
        string mensagem = codigo switch
        {
            "PredicadoDnf.DadoDesconhecido" => "O dado 'DESCONHECIDO' não pertence ao vocabulário fechado.",
            PredicadoDnfErrorCodes.OperadorIncompativelComDominio => "O operador MAIOR_IGUAL não é compatível com o dado 'PCD', de domínio booleano. Os operadores admitidos são IGUAL, DIFERENTE.",
            _ => "O valor da condição sobre 'PCD' deve ser um booleano JSON.",
        };
        erro.Error.Message.Should().Be(mensagem);
    }

    [Fact]
    public void Conferir_ValorForaDoDominio_ApontaValor()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", TipoDoDado.Opcao);
        dado.AdicionarValorDominio("ATIVO", "Ativo", 0, ativo: true);
        FieldError erro = ConferenciaDaRegraDeAplicabilidade.Conferir(Quando(("DADO_DE_TESTE", "OUTRO")), null, Catalogo(dado)).Single();
        erro.Field.Should().Be("regraDeAplicabilidade[0][0].valor");
        erro.Error.Code.Should().Be(PredicadoDnfErrorCodes.ValorForaDoDominio);
        erro.Error.Message.Should().Be("O valor 'OUTRO' da condição sobre 'DADO_DE_TESTE' não pertence ao domínio declarado.");
    }

    [Fact]
    public void ConferirSemARegraVigente_CitacoesDiversas_ConfereSomenteOQueIndependeDaRegraGravada()
    {
        CatalogoDeDados catalogo = CatalogoParaRegraSemVigente();
        PredicadoDnf regra = Quando(("TEXTO", "valor"), ("POSTERIOR", true), ("INATIVO", true),
            ("OPCAO", "VALOR"), (ModalidadeDoCandidato.Dado, "AC"));
        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.ConferirSemARegraVigente(regra, catalogo);

        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regraDeAplicabilidade[0][0].dado", ModalidadeErrorCodes.RegraCitaDadoNaoCitavel),
            ("regraDeAplicabilidade[0][1].dado", ModalidadeErrorCodes.RegraCitaDadoPosteriorAInscricao),
            ("regraDeAplicabilidade", ModalidadeErrorCodes.RegraDependeDaModalidade));
    }

    private static CatalogoDeDados CatalogoParaRegraSemVigente()
    {
        DadoCandidato texto = Declarado("TEXTO", TipoDoDado.Texto, formato: FormatoTexto.NomePessoa);
        DadoCandidato posterior = Declarado("POSTERIOR", ponto: "RESULTADO_FINAL");
        DadoCandidato inativo = Declarado("INATIVO");
        inativo.Desativar();
        DadoCandidato opcao = Declarado("OPCAO", TipoDoDado.Opcao);
        opcao.AdicionarValorDominio("VALOR", "Valor", 0, ativo: true);
        opcao.DesativarValor("VALOR");
        return Catalogo(texto, posterior, inativo, opcao, Modalidade());
    }

    private static string[] Codigos(IReadOnlyList<FieldError> erros) => [.. erros.Select(static e => e.Error.Code)];

    private static DadoCandidato Modalidade()
    {
        DadoCandidato modalidade = Derivado(ModalidadeDoCandidato.Dado, TipoDoDado.Opcao);
        modalidade.AdicionarValorDominio("AC", "Ampla concorrência", 0, ativo: true);
        return modalidade;
    }

    private static DadoCandidato Derivado(string codigo, TipoDoDado dominio = TipoDoDado.SimOuNao) =>
        CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, null, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel, Finalidade, Hipotese)).Value!;

    private static DadoCandidato Declarado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        string ponto = "INSCRICAO",
        FormatoTexto? formato = null) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, dominio == TipoDoDado.Opcao ? FonteValoresDado.Catalogo : null, formato, ponto, EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel, Finalidade, Hipotese)).Value!;

    private static CatalogoDeDados Catalogo(params DadoCandidato[] dados) => new(dados, []);

    private static PredicadoDnf Quando(params (string Dado, object Valor)[] condicoes) =>
        Predicado([.. condicoes.Select(static c =>
            CondicaoDnf.Criar(c.Dado, Operador.Igual, JsonSerializer.SerializeToElement(c.Valor)).Value!)]);

    private static PredicadoDnf Predicado(params CondicaoDnf[] condicoes) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. condicoes.Select(static c => (0, c))]).Value!;
}
