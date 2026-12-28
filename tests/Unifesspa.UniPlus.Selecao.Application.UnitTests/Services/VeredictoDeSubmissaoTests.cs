namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ApoioDoVeredictoDeSubmissao;

/// <summary>
/// O resultado da submissão considera: a ausência de resposta a um item obrigatório, um
/// impedimento, um grupo fora do mínimo/máximo ou sem o candidato, e um termo obrigatório não
/// aceito (ou aceito com versão/hash diferente) recusam a submissão — nada disso é tolerado no
/// rascunho. Os testes de grupo vazio, incompleto e completo usam o avaliador de formulário;
/// os demais verificam o resultado da submissão sobre uma avaliação pronta.
/// </summary>
public sealed class VeredictoDeSubmissaoTests
{
    private static AvaliacaoItem ItemVisivelObrigatorio(string dado, IReadOnlyList<RestricaoValor>? restricoesVioladas = null, Ternario impedido = Ternario.Falso) =>
        new(dado, "DADOS", Ternario.Verdadeiro, Ternario.Verdadeiro, restricoesVioladas ?? [], impedido);

    [Fact(DisplayName = "Avaliação sem item, grupo ou termo pendente não recusa nada")]
    public void Avaliar_SemPendencia_NaoRecusaNada()
    {
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["APELIDO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("Nanda")) },
            itens: [ItemVisivelObrigatorio("APELIDO")]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Item visível e obrigatório sem resposta recusa a submissão")]
    public void Avaliar_ItemObrigatorioSemResposta_Recusa()
    {
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["APELIDO"] = DadoResolvido.Indeterminado() },
            itens: [ItemVisivelObrigatorio("APELIDO")]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().ContainSingle(r => r.Field == "APELIDO" && r.Error.Code == "Inscricao.ItemObrigatorioAusente");
    }

    [Fact(DisplayName = "Item opcional sem resposta, com a página concluída, não pesa")]
    public void Avaliar_ItemOpcionalNaoInformado_NaoRecusa()
    {
        AvaliacaoItem item = new("APELIDO", "DADOS", Ternario.Verdadeiro, Ternario.Falso, [], Ternario.Falso);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["APELIDO"] = DadoResolvido.NaoInformado() },
            itens: [item]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Item oculto sem resposta não pesa, mesmo sendo obrigatório")]
    public void Avaliar_ItemOculto_NaoRecusa()
    {
        AvaliacaoItem item = new("APELIDO", "DADOS", Ternario.Falso, Ternario.Verdadeiro, [], Ternario.Falso);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["APELIDO"] = DadoResolvido.NaoAplicavel() },
            itens: [item]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Resposta que viola restrição recusa, mesmo com resposta presente")]
    public void Avaliar_RestricaoViolada_Recusa()
    {
        AvaliacaoItem item = ItemVisivelObrigatorio("APELIDO", restricoesVioladas: [new TamanhoTexto(1, 5)]);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["APELIDO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("Apelido Enorme")) },
            itens: [item]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().ContainSingle(r => r.Field == "APELIDO" && r.Error.Code == "Inscricao.RespostaInvalida");
    }

    public static TheoryData<RestricaoValor, string> RestricoesVioladas => new()
    {
        { new TamanhoTexto(1, 5), "Inscricao.RespostaInvalida" },
        { new FaixaNumerica(1, 5), "Inscricao.RespostaInvalida" },
        { new FormatoDeTexto("CPF"), "Inscricao.RespostaInvalida" },
        { new FormatoDeTexto("EMAIL"), "Inscricao.RespostaInvalida" },
        { new FormatoDeTexto("TELEFONE"), "Inscricao.RespostaInvalida" },
        { new FormatoDeTexto("CEP"), "Inscricao.RespostaInvalida" },
        { new FormatoDeTexto("NOME_PESSOA"), "Inscricao.RespostaInvalida" },
        { new FaixaDeData(minima: null, LimiteDeData.NoEnvio(anos: 0, dias: 0)), "Inscricao.DataForaDaFaixa" },
    };

    [Theory(DisplayName = "Campo com restrição violada recusa só pela restrição, sem esconder o campo vazio nem o de outra ocorrência")]
    [MemberData(nameof(RestricoesVioladas))]
    public void Avaliar_ObrigatorioComRestricaoViolada_RecusaSoPelaRestricao(RestricaoValor restricao, string codigo)
    {
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            SemValor("CAMPO", "VAZIO"),
            itens: [ItemVisivelObrigatorio("CAMPO", [restricao]), ItemVisivelObrigatorio("VAZIO")],
            grupos: [GrupoCom(Ocorrencia("1", [restricao]), Ocorrencia("2", []))]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("CAMPO", codigo),
            ("VAZIO", "Inscricao.ItemObrigatorioAusente"),
            ("GRUPO.1.CAMPO", codigo),
            ("GRUPO.2.CAMPO", "Inscricao.ItemObrigatorioAusente"));
    }

    [Theory(DisplayName = "Com o Geo fora do ar, o campo com restrição violada continua com uma só recusa, dependente do Geo só se a restrição citar o dado dele")]
    [InlineData(false)]
    [InlineData(true)]
    public void AvaliarDistinguindoOGeo_RestricaoViolada_UmaRecusa(bool citaODerivado)
    {
        RestricaoValor restricao = citaODerivado ? new MunicipiosDaUf("RESIDE_NA_REGIAO") : new TamanhoTexto(1, 5);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(SemValor("CAMPO"), itens: [ItemVisivelObrigatorio("CAMPO", [restricao])]);

        IReadOnlyList<RecusaDaSubmissao> recusas = VeredictoDeSubmissao.AvaliarDistinguindoOGeo(
            avaliacao, SemTermos, SemAceites, DiaDoEnvio, GeoComGrupoCondicional());

        recusas.Select(static r => (r.Recusa.Error.Code, r.DependeDoGeo)).Should().Equal(("Inscricao.RespostaInvalida", citaODerivado));
    }

    private static Dictionary<string, DadoResolvido> SemValor(params string[] dados) =>
        dados.ToDictionary(static dado => dado, static _ => DadoResolvido.Indeterminado(), StringComparer.Ordinal);

    private static AvaliacaoOcorrencia Ocorrencia(string id, IReadOnlyList<RestricaoValor> violadas) =>
        new(id, [ItemVisivelObrigatorio("CAMPO", violadas)], SemValor("CAMPO"), EstadoDado.Indeterminado);

    private static AvaliacaoGrupo GrupoCom(params AvaliacaoOcorrencia[] ocorrencias) => new(
        "GRUPO", "DADOS", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido,
        ContagemValida: true, OcorrenciaDoCandidatoValida: true, Ocorrencias: ocorrencias);

    [Fact(DisplayName = "Campo que impede o envio e viola restrição recusa pelas duas razões, nessa ordem")]
    public void Avaliar_ImpedimentoComRestricaoViolada_RecusaAsDuas()
    {
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["CAMPO"] = DadoResolvido.Indeterminado() },
            itens: [ItemVisivelObrigatorio("CAMPO", [new TamanhoTexto(1, 5)], Ternario.Verdadeiro)]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Select(static r => r.Error.Code).Should().Equal("Inscricao.Impedimento", "Inscricao.RespostaInvalida");
    }

    [Fact(DisplayName = "Resposta que impede a inscrição recusa a submissão")]
    public void Avaliar_Impedimento_Recusa()
    {
        AvaliacaoItem item = ItemVisivelObrigatorio("CONDICAO_IMPEDITIVA", impedido: Ternario.Verdadeiro);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["CONDICAO_IMPEDITIVA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true)) },
            itens: [item]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().ContainSingle(r => r.Field == "CONDICAO_IMPEDITIVA" && r.Error.Code == "Inscricao.Impedimento");
    }

    [Fact(DisplayName = "Grupo visível fora do mínimo/máximo, sem o candidato, recusa cada violação")]
    public void Avaliar_GrupoContagemInvalidaESemCandidato_RecusaAsDuas()
    {
        AvaliacaoGrupo grupo = new(
            "COMPOSICAO_FAMILIAR", "DADOS", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido,
            ContagemValida: false, OcorrenciaDoCandidatoValida: false, Ocorrencias: []);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), grupos: [grupo]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().Contain(r => r.Field == "COMPOSICAO_FAMILIAR" && r.Error.Code == "Inscricao.GrupoContagemInvalida");
        recusas.Should().Contain(r => r.Field == "COMPOSICAO_FAMILIAR" && r.Error.Code == "Inscricao.GrupoCandidatoAusente");
    }

    [Fact]
    public void Avaliar_GrupoObrigatorioSemItens_InformaAusencia()
    {
        AvaliacaoFormulario avaliacao = AvaliarGrupo(null);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        avaliacao.Grupos.Single().Estado.Should().Be(EstadoDado.Indeterminado);
        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            ("GRUPO", "Inscricao.ItemObrigatorioAusente", "O grupo 'GRUPO' é obrigatório e ainda não tem ninguém informado."));
    }

    [Fact]
    public void Avaliar_GrupoObrigatorioComItemIncompleto_InformaPendencia()
    {
        AvaliacaoFormulario avaliacao = AvaliarGrupo([new OcorrenciaRespondida("1", new Dictionary<string, JsonElement>(StringComparer.Ordinal))]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        avaliacao.Grupos.Single().Estado.Should().Be(EstadoDado.Indeterminado);
        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            ("GRUPO", "Inscricao.ItemObrigatorioAusente", "Há pessoa com informação pendente no grupo 'GRUPO'."),
            ("GRUPO.1.CAMPO", "Inscricao.ItemObrigatorioAusente", "O item 'CAMPO' é obrigatório e está sem resposta."));
    }

    [Fact]
    public void Avaliar_GrupoObrigatorioComContagemInvalidaEItemCompleto_InformaGrupoIncompleto()
    {
        AvaliacaoOcorrencia item = new("1", [], SemValor(), EstadoDado.Resolvido);
        AvaliacaoGrupo grupo = new("GRUPO", "DADOS", Ternario.Verdadeiro, Ternario.Verdadeiro, EstadoDado.Indeterminado, false, true, [item]);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(SemValor(), grupos: [grupo]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            ("GRUPO", "Inscricao.GrupoContagemInvalida", "O número de ocorrências do grupo não respeita o mínimo ou o máximo exigido."),
            ("GRUPO", "Inscricao.ItemObrigatorioAusente", "O grupo 'GRUPO' é obrigatório e está incompleto."));
    }

    [Fact]
    public void Avaliar_GrupoComItemIncompletoSemPerguntaObrigatoria_InformaPendencia()
    {
        AvaliacaoItem pergunta = new("CAMPO", "DADOS", Ternario.Indeterminado, Ternario.Indeterminado, [], Ternario.Falso);
        AvaliacaoOcorrencia item = new("1", [pergunta], SemValor("CAMPO"), EstadoDado.Indeterminado);
        AvaliacaoGrupo grupo = new("GRUPO", "DADOS", Ternario.Verdadeiro, Ternario.Verdadeiro, EstadoDado.Indeterminado, true, true, [item]);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(SemValor(), grupos: [grupo]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            ("GRUPO", "Inscricao.ItemObrigatorioAusente", "Há pessoa com informação pendente no grupo 'GRUPO'."));
    }

    [Fact]
    public void Avaliar_GrupoObrigatorioCompleto_NaoRecusaGrupo()
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { ["CAMPO"] = JsonSerializer.SerializeToElement("Resposta") };
        AvaliacaoFormulario avaliacao = AvaliarGrupo([new OcorrenciaRespondida("1", respostas)]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        avaliacao.Grupos.Single().Estado.Should().Be(EstadoDado.Resolvido);
        recusas.Should().BeEmpty();
    }

    private static AvaliacaoFormulario AvaliarGrupo(IReadOnlyList<OcorrenciaRespondida>? ocorrencias)
    {
        DefinicaoItem item = new("CAMPO", null, Obrigatoriedade.Sempre, []);
        DefinicaoGrupo grupo = new("GRUPO", null, Obrigatoriedade.Sempre, 0, null, [item], false);
        DefinicaoFormulario formulario = new([new DefinicaoPagina("DADOS", null, [], [grupo])], [], []);
        EntradaAvaliacaoFormulario entrada = EntradaAvaliacaoFormulario.SoComRespostas(new Dictionary<string, JsonElement>(StringComparer.Ordinal));
        if (ocorrencias is not null)
            entrada = entrada with { RespostasDosGrupos = new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal) { ["GRUPO"] = ocorrencias } };
        return AvaliadorFormulario.Avaliar(formulario, entrada);
    }

    [Fact(DisplayName = "Item obrigatório sem resposta dentro de uma ocorrência de grupo também recusa")]
    public void Avaliar_ItemObrigatorioSemRespostaDentroDoGrupo_Recusa()
    {
        AvaliacaoItem itemDoMembro = ItemVisivelObrigatorio("RG_NUMERO_MEMBRO");
        AvaliacaoOcorrencia ocorrencia = new(
            "membro-1", [itemDoMembro],
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["RG_NUMERO_MEMBRO"] = DadoResolvido.Indeterminado() },
            EstadoDado.Indeterminado);
        AvaliacaoGrupo grupo = new(
            "COMPOSICAO_FAMILIAR", "DADOS", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Indeterminado,
            ContagemValida: true, OcorrenciaDoCandidatoValida: true, Ocorrencias: [ocorrencia]);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), grupos: [grupo]);

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio);

        recusas.Should().ContainSingle(r => r.Field == "COMPOSICAO_FAMILIAR.membro-1.RG_NUMERO_MEMBRO" && r.Error.Code == "Inscricao.ItemObrigatorioAusente");
    }

    [Fact(DisplayName = "As recusas seguem a ordem dos itens, de cada grupo e suas ocorrências e dos termos")]
    public void Avaliar_ItensGruposEOcorrenciasETermos_RecusaNaOrdemDaAvaliacao()
    {
        AvaliacaoFormulario avaliacao = AvaliacaoComRecusasEmTodasAsPartes();
        IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> exigido = TermoExigido("DECLARACAO_VERACIDADE", Guid.NewGuid(), new string('a', 64));

        IReadOnlyList<FieldError> recusas = VeredictoDeSubmissao.Avaliar(avaliacao, exigido, SemAceites, DiaDoEnvio);

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("APELIDO", "Inscricao.ItemObrigatorioAusente"),
            ("GRUPO_1", "Inscricao.GrupoContagemInvalida"),
            ("GRUPO_1.membro-1.NOME_MEMBRO", "Inscricao.ItemObrigatorioAusente"),
            ("GRUPO_2", "Inscricao.GrupoContagemInvalida"),
            ("GRUPO_2.membro-2.NOME_MEMBRO", "Inscricao.ItemObrigatorioAusente"),
            (CodigoPrefixado, "Inscricao.TermoNaoAceito"));
    }

    [Fact(DisplayName = "Contagem abaixo do mínimo em grupo de obrigatoriedade indeterminada depende do Geo; as demais recusas não")]
    public void AvaliarDistinguindoOGeo_GrupoAbaixoDoMinimoComObrigatoriedadeIndeterminada_DistingueRecusaDependente()
    {
        AvaliacaoFormulario avaliacao = AvaliacaoComRecusasEmTodasAsPartes(Ternario.Indeterminado);
        IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> exigido = TermoExigido("DECLARACAO_VERACIDADE", Guid.NewGuid(), new string('a', 64));

        IReadOnlyList<RecusaDaSubmissao> recusas = VeredictoDeSubmissao.AvaliarDistinguindoOGeo(
            avaliacao, exigido, SemAceites, DiaDoEnvio, GeoComGrupoCondicional());

        recusas.Select(static r => (r.Recusa.Field, r.Recusa.Error.Code, r.DependeDoGeo)).Should().Equal(
            ("APELIDO", "Inscricao.ItemObrigatorioAusente", false),
            ("GRUPO_1", "Inscricao.GrupoContagemInvalida", true),
            ("GRUPO_1.membro-1.NOME_MEMBRO", "Inscricao.ItemObrigatorioAusente", false),
            ("GRUPO_2", "Inscricao.GrupoContagemInvalida", false),
            ("GRUPO_2.membro-2.NOME_MEMBRO", "Inscricao.ItemObrigatorioAusente", false),
            (CodigoPrefixado, "Inscricao.TermoNaoAceito", false));
    }

    private static AvaliacaoFormulario AvaliacaoComRecusasEmTodasAsPartes(Ternario obrigatoriedadeDoPrimeiroGrupo = Ternario.Falso) =>
        AvaliacaoCom(
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["APELIDO"] = DadoResolvido.Indeterminado() },
            itens: [ItemVisivelObrigatorio("APELIDO")],
            termos: [new AvaliacaoTermo(CodigoPrefixado, Ternario.Verdadeiro, Ternario.Verdadeiro)],
            grupos: [GrupoComRecusas("GRUPO_1", "membro-1", obrigatoriedadeDoPrimeiroGrupo), GrupoComRecusas("GRUPO_2", "membro-2", Ternario.Falso)]);

    private static AvaliacaoGrupo GrupoComRecusas(string codigo, string id, Ternario obrigatorio)
    {
        AvaliacaoOcorrencia ocorrencia = new(
            id, [ItemVisivelObrigatorio("NOME_MEMBRO")],
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["NOME_MEMBRO"] = DadoResolvido.Indeterminado() },
            EstadoDado.Indeterminado);
        return new(codigo, "DADOS", Ternario.Verdadeiro, obrigatorio, EstadoDado.Indeterminado,
            ContagemValida: false, OcorrenciaDoCandidatoValida: true, Ocorrencias: [ocorrencia]);
    }

    private static DependenciaDoGeo GeoComGrupoCondicional()
    {
        const string derivado = "RESIDE_NA_REGIAO";
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, CondicaoDnf.Criar(derivado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DefinicaoGrupo grupo = new("GRUPO_1", null, Obrigatoriedade.Quando(predicado), 2, null, [], false);
        DefinicaoFormulario definicao = new([new DefinicaoPagina("DADOS", null, [], [grupo])], [], []);
        return new(definicao, new HashSet<string>([derivado], StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
    }

}
