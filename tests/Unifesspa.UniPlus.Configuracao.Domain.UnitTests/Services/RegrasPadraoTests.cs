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
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Cadastro do derivado por regra do administrador e das suas regras padrão (ADR-0136): o que a
/// regra pode citar e contribuir, e o que o catálogo recusa — ciclo, resolução antes da
/// dependência, proteção mais fraca que a dela e citação nova de dado ou valor desativado.
/// </summary>
public sealed class RegrasPadraoTests
{
    private const string Finalidade = "Enquadramento na reserva de vagas.";
    private const HipoteseLegalTratamento Hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;

    [Fact(DisplayName = "Derivado booleano é escalar sem fonte; o categórico é multivalorado de valores próprios")]
    public void CriarDerivado_FormaPeloDominio()
    {
        DadoCandidato booleano = Derivado("EGRESSO_REDE_PUBLICA");
        DadoCandidato categorico = Derivado("PERFIS", TipoDoDado.Opcao);

        booleano.Should().BeEquivalentTo(new
        {
            Origem = OrigemDado.Calculado,
            Cardinalidade = QuantidadeDeValores.ValorUnico,
            FonteValores = (FonteValoresDado?)null,
            Binding = "REGRA_DE_CALCULO:EGRESSO_REDE_PUBLICA",
            SemeadoPeloSistema = false,
        });
        categorico.Should().BeEquivalentTo(new { Cardinalidade = QuantidadeDeValores.VariosValores, FonteValores = FonteValoresDado.Catalogo });
    }

    [Fact(DisplayName = "Derivado por regra de domínio texto é recusado no domínio")]
    public void CriarDerivado_Texto_Recusa() =>
        CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado("NOME_DERIVADO", "Nome", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.Texto, null, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese))
            .Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(DadoCandidatoErrorCodes.DerivadoPorRegraSoBooleanoOuCategorico);

    [Theory(DisplayName = "Domínio do derivado no cadastro: ausente é obrigatório, fora do vocabulário é inválido")]
    [InlineData(null, DadoCandidatoErrorCodes.DominioObrigatorio)]
    [InlineData("INEXISTENTE", DadoCandidatoErrorCodes.DominioInvalido)]
    public void CriarDerivado_DominioAusenteOuInvalido_RecusaComOCodigoDoDominio(string? codigoDoDominio, string codigo) =>
        CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado("DERIVADO", "Derivado", "Descrição do dado."),
            new DefinicaoDoDado(CodigoInformado<TipoDoDado>.Ler(codigoDoDominio), null, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese))
            .Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("dominio", codigo));

    [Fact(DisplayName = "Dado declarado não tem regras padrão")]
    public void Definir_DadoDeclarado_Recusa()
    {
        DadoCandidato declarado = Declarado("TEM_RENDA");

        declarado.DefinirRegrasPadrao([Booleana(("TEM_RENDA", true))], Catalogo(declarado))
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra);
    }

    [Fact(DisplayName = "Regras válidas substituem as anteriores e a lista vazia as remove")]
    public void Definir_Valida_Substitui()
    {
        DadoCandidato renda = Declarado("TEM_RENDA");
        DadoCandidato derivado = Derivado("EGRESSO_REDE_PUBLICA");
        CatalogoDeDados catalogo = Catalogo(renda, derivado);

        derivado.DefinirRegrasPadrao([Booleana(("TEM_RENDA", true))], catalogo).IsSuccess.Should().BeTrue();
        derivado.RegrasPadrao.Should().ContainSingle();

        derivado.DefinirRegrasPadrao([], catalogo).IsSuccess.Should().BeTrue();
        derivado.RegrasPadrao.Should().BeEmpty();
    }

    [Fact(DisplayName = "O categórico contribui um dos seus valores")]
    public void Definir_ContribuiValorDoCategorico_Aceita()
    {
        Result resultado = DefinirContribuicao(TipoDoDado.Opcao, "EJA");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Theory(DisplayName = "O categórico não contribui valor que não é seu; o booleano não contribui código")]
    [InlineData(TipoDoDado.Opcao, "XYZ")]
    [InlineData(TipoDoDado.SimOuNao, "EJA")]
    public void Definir_ContribuiForaDoDominio_Recusa(TipoDoDado dominio, string contribui) =>
        DefinirContribuicao(dominio, contribui).Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "regras[0]",
            Error = new { Code = DerivacaoDoDadoErrorCodes.ContribuiForaDoDominio },
        }, "a recusa aponta a regra que contribui fora do domínio");

    [Fact(DisplayName = "Texto não entra em predicado de regra")]
    public void Definir_CitaTexto_Recusa()
    {
        DadoCandidato nome = Declarado("NOME", TipoDoDado.Texto, formato: FormatoTexto.NomePessoa);
        DadoCandidato derivado = Derivado("TEM_NOME");

        derivado.DefinirRegrasPadrao([Booleana(("NOME", "MARIA"))], Catalogo(nome, derivado))
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel);
    }

    [Fact(DisplayName = "Dado de membro de grupo não entra em predicado de regra padrão: fora da ocorrência, não tem valor único")]
    public void Definir_CitaDadoDeMembro_Recusa()
    {
        DadoCandidato sobGuarda = Declarado("SOB_GUARDA_MEMBRO_FAMILIA", escopo: EscopoDado.MembroGrupo);
        DadoCandidato derivado = Derivado("TEM_MENOR_SOB_GUARDA");

        derivado.DefinirRegrasPadrao([Booleana(("SOB_GUARDA_MEMBRO_FAMILIA", true))], Catalogo(sobGuarda, derivado))
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel);
    }

    [Fact(DisplayName = "O derivado não protege menos que um dado que ele cita")]
    public void Definir_ClassificacaoMaisFraca_Recusa()
    {
        DadoCandidato pcd = Declarado("PCD", classificacao: ClassificacaoDeProtecao.Sensivel);
        DadoCandidato derivado = Derivado("ATENDIMENTO_PRIORITARIO", classificacao: ClassificacaoDeProtecao.Pessoal);

        derivado.DefinirRegrasPadrao([Booleana(("PCD", true))], Catalogo(pcd, derivado))
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia);
    }

    [Fact(DisplayName = "O derivado não resolve em fase anterior à de um dado que ele cita")]
    public void Definir_PontoResolucaoAnteriorAoDadoCitado_Recusa() =>
        DefinirRegraQueCitaOCertificado("INSCRICAO").Error!.Code.Should().Be(DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia);

    [Fact(DisplayName = "O derivado resolve na mesma fase do dado que ele cita")]
    public void Definir_PontoResolucaoDoDadoCitado_Aceita()
    {
        Result resultado = DefinirRegraQueCitaOCertificado("HABILITACAO");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Regras que fecham ciclo entre derivados são recusadas")]
    public void Definir_Ciclo_Recusa()
    {
        DadoCandidato a = Derivado("DERIVADO_A");
        DadoCandidato b = Derivado("DERIVADO_B");
        CatalogoDeDados catalogo = Catalogo(a, b);
        a.DefinirRegrasPadrao([Booleana(("DERIVADO_B", true))], catalogo).IsSuccess.Should().BeTrue();

        b.DefinirRegrasPadrao([Booleana(("DERIVADO_A", true))], catalogo)
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.CicloEntreDerivados);
    }

    [Fact(DisplayName = "Dado desativado recusa citação nova e mantém a que a regra já fazia")]
    public void Definir_DadoDesativado_SoRecusaCitacaoNova()
    {
        (DadoCandidato derivado, CatalogoDeDados catalogo) = DerivadoQueCitaRendaComRendaEBolsaDesativadas();

        derivado.DefinirRegrasPadrao([Booleana(("TEM_RENDA", false))], catalogo).IsSuccess.Should().BeTrue();
        derivado.DefinirRegrasPadrao([Booleana(("TEM_RENDA", false)), Booleana(("TEM_BOLSA", true))], catalogo)
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "regras[1]",
                Error = new { Code = DadoCandidatoErrorCodes.RegraCitaDadoDesativado },
            }, "a recusa aponta a regra que passou a citar o dado desativado");
    }

    [Fact(DisplayName = "Valor desativado do próprio categórico não recebe contribuição nova")]
    public void Definir_ContribuiValorDesativado_Recusa()
    {
        DadoCandidato renda = Declarado("TEM_RENDA");
        DadoCandidato derivado = Derivado("PERFIS", TipoDoDado.Opcao);
        derivado.AdicionarValorDominio("EJA", "Educação de jovens e adultos", 0, ativo: true);
        derivado.DesativarValor("EJA");

        derivado.DefinirRegrasPadrao([Regra("EJA", ("TEM_RENDA", true))], Catalogo(renda, derivado))
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.RegraCitaValorDesativado);
    }

    [Fact(DisplayName = "As recusas de regras distintas se acumulam, cada uma no índice da sua regra")]
    public void Definir_RecusasAcumuladas()
    {
        DadoCandidato pcd = Declarado("PCD", classificacao: ClassificacaoDeProtecao.Sensivel);
        DadoCandidato nome = Declarado("NOME", TipoDoDado.Texto, formato: FormatoTexto.NomePessoa);
        DadoCandidato derivado = Derivado("DERIVADO", classificacao: ClassificacaoDeProtecao.Pessoal);

        Result resultado = derivado.DefinirRegrasPadrao(
            [Booleana(("PCD", true)), Booleana(("NOME", "MARIA"))], Catalogo(pcd, nome, derivado));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("regras[0]", DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia),
            ("regras[1]", DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel),
        ]);
    }

    [Fact(DisplayName = "Dado não citável não aparece na mensagem de recusa")]
    public void Definir_DadoNaoCitavel_MensagemNaoRepeteCodigo()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", TipoDoDado.Texto, formato: FormatoTexto.NomePessoa);
        DadoCandidato derivado = Derivado("DERIVADO");

        Result resultado = derivado.DefinirRegrasPadrao([Booleana(("DADO_DE_TESTE", "texto"))], Catalogo(dado, derivado));

        FieldError erro = resultado.Errors.Single();
        erro.Field.Should().Be("regras[0]");
        erro.Error.Code.Should().Be(DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel);
        erro.Error.Message.Should().NotContain("DADO_DE_TESTE");
    }

    [Fact(DisplayName = "Dependência mais protegida não aparece na mensagem de recusa")]
    public void Definir_ClassificacaoMaisFraca_MensagemNaoRepeteCodigo()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", classificacao: ClassificacaoDeProtecao.Sensivel);
        DadoCandidato derivado = Derivado("DERIVADO", classificacao: ClassificacaoDeProtecao.Pessoal);

        Result resultado = derivado.DefinirRegrasPadrao([Booleana(("DADO_DE_TESTE", true))], Catalogo(dado, derivado));

        FieldError erro = resultado.Errors.Single();
        erro.Field.Should().Be("regras[0]");
        erro.Error.Code.Should().Be(DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia);
        erro.Error.Message.Should().NotContain("DADO_DE_TESTE");
    }

    [Fact(DisplayName = "Dependência posterior não aparece na mensagem, que preserva as fases")]
    public void Definir_PontoAnterior_MensagemNaoRepeteCodigo()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", ponto: "HABILITACAO");
        DadoCandidato derivado = Derivado("DERIVADO", ponto: "INSCRICAO");
        PrecedenciaFase precedencia = PrecedenciaFase.Criar("INSCRICAO", "HABILITACAO", permiteSobreposicao: false, []).Value!;

        Result resultado = derivado.DefinirRegrasPadrao([Booleana(("DADO_DE_TESTE", true))], new([dado, derivado], [precedencia]));

        FieldError erro = resultado.Errors.Single();
        erro.Field.Should().Be("regras[0]");
        erro.Error.Code.Should().Be(DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia);
        erro.Error.Message.Should().NotContain("DADO_DE_TESTE").And.Contain("INSCRICAO").And.Contain("HABILITACAO");
    }

    [Fact(DisplayName = "Dado desativado não aparece na mensagem de recusa")]
    public void Definir_DadoDesativado_MensagemNaoRepeteCodigo()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE");
        DadoCandidato derivado = Derivado("DERIVADO");
        dado.Desativar();

        Result resultado = derivado.DefinirRegrasPadrao([Booleana(("DADO_DE_TESTE", true))], Catalogo(dado, derivado));

        FieldError erro = resultado.Errors.Single();
        erro.Field.Should().Be("regras[0]");
        erro.Error.Code.Should().Be(DadoCandidatoErrorCodes.RegraCitaDadoDesativado);
        erro.Error.Message.Should().NotContain("DADO_DE_TESTE");
    }

    [Fact(DisplayName = "Valor desativado e seu dado não aparecem na mensagem de recusa")]
    public void Definir_ValorDesativado_MensagemNaoRepeteCodigos()
    {
        DadoCandidato dado = Declarado("DADO_DE_TESTE", TipoDoDado.Opcao);
        dado.AdicionarValorDominio("VALOR_DE_TESTE", "Valor", 0, ativo: true).IsSuccess.Should().BeTrue();
        dado.DesativarValor("VALOR_DE_TESTE").IsSuccess.Should().BeTrue();
        DadoCandidato derivado = Derivado("DERIVADO");

        Result resultado = derivado.DefinirRegrasPadrao([Booleana(("DADO_DE_TESTE", "VALOR_DE_TESTE"))], Catalogo(dado, derivado));

        FieldError erro = resultado.Errors.Single(e => e.Error.Code == DadoCandidatoErrorCodes.RegraCitaValorDesativado);
        erro.Field.Should().Be("regras[0]");
        erro.Error.Message.Should().NotContain("DADO_DE_TESTE").And.NotContain("VALOR_DE_TESTE");
    }

    private static Result DefinirContribuicao(TipoDoDado dominio, string contribui)
    {
        DadoCandidato renda = Declarado("TEM_RENDA");
        DadoCandidato derivado = Derivado("PERFIS", dominio);
        if (dominio == TipoDoDado.Opcao)
        {
            derivado.AdicionarValorDominio("EJA", "Educação de jovens e adultos", 0, ativo: true);
        }

        return derivado.DefinirRegrasPadrao([Regra(contribui, ("TEM_RENDA", true))], Catalogo(renda, derivado));
    }

    private static Result DefinirRegraQueCitaOCertificado(string pontoDoDerivado)
    {
        DadoCandidato certificado = Declarado("CERTIFICADO_EMITIDO", ponto: "HABILITACAO");
        DadoCandidato derivado = Derivado("PENDENTE_DE_CERTIFICADO", ponto: pontoDoDerivado);
        PrecedenciaFase[] precedencias =
        [
            PrecedenciaFase.Criar("INSCRICAO", "RESULTADO_FINAL", permiteSobreposicao: false, []).Value!,
            PrecedenciaFase.Criar("RESULTADO_FINAL", "HABILITACAO", permiteSobreposicao: false, []).Value!,
        ];

        return derivado.DefinirRegrasPadrao(
            [Booleana(("CERTIFICADO_EMITIDO", false))], new CatalogoDeDados([certificado, derivado], precedencias));
    }

    private static (DadoCandidato Derivado, CatalogoDeDados Catalogo) DerivadoQueCitaRendaComRendaEBolsaDesativadas()
    {
        DadoCandidato renda = Declarado("TEM_RENDA");
        DadoCandidato bolsa = Declarado("TEM_BOLSA");
        DadoCandidato derivado = Derivado("VULNERAVEL");
        CatalogoDeDados catalogo = Catalogo(renda, bolsa, derivado);
        derivado.DefinirRegrasPadrao([Booleana(("TEM_RENDA", false))], catalogo).IsSuccess.Should().BeTrue();
        renda.Desativar();
        bolsa.Desativar();
        return (derivado, catalogo);
    }

    private static DadoCandidato Derivado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        string ponto = "INSCRICAO",
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Sensivel) =>
        CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, null, null, null, ponto, EscopoDado.Candidato, classificacao, Finalidade, Hipotese)).Value!;

    private static DadoCandidato Declarado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        string ponto = "INSCRICAO",
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal,
        FormatoTexto? formato = null,
        EscopoDado escopo = EscopoDado.Candidato) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, dominio == TipoDoDado.Opcao ? FonteValoresDado.Catalogo : null, formato, ponto, escopo, classificacao, Finalidade, Hipotese)).Value!;

    private static CatalogoDeDados Catalogo(params DadoCandidato[] dados) => new(dados, []);

    private static RegraDerivacao Booleana((string Dado, object Valor) condicao) =>
        RegraDerivacao.CriarBooleana(Quando(condicao));

    private static RegraDerivacao Regra(string contribui, (string Dado, object Valor) condicao) =>
        RegraDerivacao.Criar(Quando(condicao), contribui).Value!;

    private static PredicadoDnf Quando((string Dado, object Valor) condicao) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(condicao.Dado, Operador.Igual, JsonSerializer.SerializeToElement(condicao.Valor)).Value!)]).Value!;
}
