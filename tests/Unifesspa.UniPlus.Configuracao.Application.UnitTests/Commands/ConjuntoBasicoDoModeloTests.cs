namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.ConteudosDeModeloParaTeste;
using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

/// <summary>O conjunto básico no modelo de inscrição gravado antes de o conjunto ganhar itens.</summary>
public sealed class ConjuntoBasicoDoModeloTests
{
    private static readonly Dictionary<string, string> Formatos = new(StringComparer.Ordinal)
    {
        ["NOME"] = "LIVRE",
        ["NOME_SOCIAL"] = "NOME_PESSOA",
        ["CPF"] = "CPF",
        ["CIN_NUMERO"] = "CPF",
        ["DOCUMENTO_IDENTIFICACAO_NUMERO"] = "LIVRE",
        ["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = "LIVRE",
        ["RG_NUMERO"] = "LIVRE",
        ["RG_ORGAO_EMISSOR_OUTRO"] = "LIVRE",
        ["PASSAPORTE_NUMERO"] = "LIVRE",
        ["RNM_NUMERO"] = "LIVRE",
        ["NOME_MAE"] = "NOME_PESSOA",
        ["NOME_PAI"] = "NOME_PESSOA",
        ["EMAIL"] = "EMAIL",
        ["TELEFONE"] = "TELEFONE",
        ["NOME_COMUNIDADE"] = "LIVRE",
    };

    private static readonly PaginaDoModelo Dados = new("DADOS", 1, TipoPaginaFormulario.Secao, null, "Dados", null, null, null);

    [Fact(DisplayName = "O modelo de inscrição gravado sem os dados de sexo e gênero os recebe na seção dos dados básicos, sem repetir a ordem de nenhum item")]
    public void Mesclar_ModeloGravadoAntesDosTresDados_RecebeOsItensSemColidir()
    {
        ConteudoDoModelo legado = ModeloGravadoAntesDosTresDados();

        ConteudoDoModelo mesclado = ConjuntoBasicoDoModelo.Mesclar(legado, Formatos);

        mesclado.Itens.Select(static i => i.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
        mesclado.Itens.Select(static i => i.Ordem).Should().OnlyHaveUniqueItems();
        int ultimoDaSecao = mesclado.Itens.Where(static i => i.PaginaCodigo == ConjuntoBasicoDaInscricao.CodigoDaSecao).Max(static i => i.Ordem);
        mesclado.Itens.Single(static i => i.DadoCodigo == "BAIXA_RENDA").Ordem.Should().BeGreaterThan(ultimoDaSecao, "o item do administrador segue depois da seção");
    }

    [Fact(DisplayName = "O modelo com a seção dos dados básicos fora da ordem do conjunto sai na ordem e com os rótulos do conjunto")]
    public void Mesclar_SecaoForaDaOrdem_SaiNaOrdemDoConjunto()
    {
        ConteudoDoModelo completo = ConteudoComOConjunto();
        ItemDoModelo[] doConjunto = [.. completo.Itens.Where(i => i.PaginaCodigo == ConjuntoBasicoDaInscricao.CodigoDaSecao)];
        ItemDoModelo sexo = doConjunto.Single(static i => i.DadoCodigo == "SEXO");
        ItemDoModelo[] sexoNoFim = [.. doConjunto.Where(static i => i.DadoCodigo != "SEXO"), sexo.ComRotulo("Sexo")];
        ConteudoDoModelo legado = completo with { Itens = [.. sexoNoFim.Select(static (item, ordem) => item with { Ordem = ordem })] };

        ConteudoDoModelo mesclado = ConjuntoBasicoDoModelo.Mesclar(legado, Formatos);

        mesclado.Itens.OrderBy(static i => i.Ordem).Select(static i => i.DadoCodigo)
            .Should().Equal(ConjuntoBasicoDaInscricao.Itens.Select(static i => i.DadoCodigo));
        mesclado.Itens.Single(static i => i.DadoCodigo == "SEXO").Apresentacao.Rotulo.Should().Be("Sexo biológico");
    }

    [Fact(DisplayName = "O modelo de inscrição, como aplicado, traz o conjunto básico na seção reservada")]
    public void ComoAplicado_ModeloDeInscricao_TrazOConjuntoBasico()
    {
        ModeloFormulario modelo = ModeloGravado(DaInscricao);

        ConteudoDoModelo aplicado = ConjuntoBasicoDoModelo.ComoAplicado(modelo, []);

        aplicado.Itens.Select(static i => i.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
    }

    [Fact(DisplayName = "O modelo facultativo que serve à fase de inscrição, como aplicado, também traz o conjunto básico")]
    public void ComoAplicado_ServeAInscricaoFacultativo_TrazOConjuntoBasico()
    {
        ModeloFormulario modelo = ModeloGravado(new DeclaracaoDoFormulario(ServeAFaseDeInscricao: true, Obrigatorio: false));

        ConteudoDoModelo aplicado = ConjuntoBasicoDoModelo.ComoAplicado(modelo, []);

        aplicado.Itens.Select(static i => i.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
    }

    [Fact(DisplayName = "O modelo de outra fase, como aplicado, é o conteúdo gravado")]
    public void ComoAplicado_OutraFase_DevolveOConteudoGravado()
    {
        ModeloFormulario modelo = ModeloGravado(DeOutraFaseObrigatoria);

        ConteudoDoModelo aplicado = ConjuntoBasicoDoModelo.ComoAplicado(modelo, []);

        aplicado.Should().BeSameAs(modelo.Conteudo);
    }

    [Fact(DisplayName = "Na escrita, o modelo que serve à fase de inscrição recebe a seção dos dados básicos, obrigatório ou facultativo")]
    public void ComASecaoDosDadosBasicos_ServeAInscricao_MesclaOConjunto()
    {
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada();

        (ConteudoDoModeloInput? mesclada, _) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(
            entrada, new DeclaracaoDoFormulario(ServeAFaseDeInscricao: true, Obrigatorio: false));

        mesclada!.Itens!.Select(static i => i.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
    }

    [Fact(DisplayName = "Na escrita, o modelo de outra fase não recebe a seção dos dados básicos")]
    public void ComASecaoDosDadosBasicos_OutraFase_DevolveAEntradaSemMudar()
    {
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada();

        (ConteudoDoModeloInput? mesclada, List<FieldError> erros) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(entrada, DeOutraFaseObrigatoria);

        mesclada.Should().BeSameAs(entrada);
        erros.Should().BeEmpty();
    }

    [Fact(DisplayName = "Na escrita, a declaração ausente não mescla o conjunto: a recusa dela é do cadastro")]
    public void ComASecaoDosDadosBasicos_SemDeclaracao_DevolveAEntradaSemMudar()
    {
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada();

        (ConteudoDoModeloInput? mesclada, _) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(entrada, null);

        mesclada.Should().BeSameAs(entrada);
    }

    [Fact(DisplayName = "O item do cliente na seção dos dados básicos não gera recusa de estrutura no domínio: só a escrita recusa a seção reservada")]
    public void ConferirCriacao_ItemDoClienteNaSecaoReservada_NaoRecusaAEstrutura()
    {
        ItemDoModelo doCliente = ItemOpcionalDeBaixaRenda(0) with { PaginaCodigo = ConjuntoBasicoDaInscricao.CodigoDaSecao };
        ConteudoDoModelo mesclado = ConjuntoBasicoDoModelo.Mesclar(new ConteudoDoModelo("Modelo", [Secao, Revisao], [doCliente], [], [], []), Formatos);

        List<FieldError> erros = ModeloFormulario.ConferirCriacao(
            "MODELO_DO_TESTE", new DescritivoDoModelo("Modelo do teste", null, null), DaInscricao, mesclado,
            DadosCalculadosDoCatalogo.De(DerivadosDoSistema.ComAsDoSistema([]).Select(static d => new DadoCalculadoDoCatalogo(d.Key, d.Key, "INSCRICAO", d.Value))), leitura: LeituraDoConteudoDoModelo.Inteira(mesclado), dadosRecusadosPeloCatalogo: new HashSet<string>(StringComparer.Ordinal));

        erros.Select(static e => (e.Field, e.Error.Code)).Should().BeEmpty();
    }

    [Fact]
    public void ComASecaoDosDadosBasicos_SemItensBasicos_RepoeConjunto()
    {
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada();
        (ConteudoDoModeloInput? mesclada, List<FieldError> erros) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(entrada, DaInscricao);
        erros.Should().BeEmpty();
        mesclada!.Itens!.Select(static i => i.DadoCodigo).Should().BeEquivalentTo(ConjuntoBasicoDaInscricao.Dados);
    }

    [Fact]
    public void ComASecaoDosDadosBasicos_DocumentoAlterado_Recusa()
    {
        DadoColetadoInput doConjunto = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO");
        DadoColetadoInput alterado = doConjunto with { Regras = doConjunto.Regras! with { Restricoes = [new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new OpcoesCondicionadasInput(["RG"])])] } };
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada() with { Itens = [alterado] };
        (_, List<FieldError> erros) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(entrada, DaInscricao);
        erros.Should().ContainSingle(e => e.Error.Code == "EstruturaFormulario.DadoBasicoAlterado");
    }

    [Fact]
    public void ComASecaoDosDadosBasicos_DocumentoOmitido_RepoeOpcoesDoConjunto()
    {
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada();
        (ConteudoDoModeloInput? mesclada, List<FieldError> erros) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(entrada, DaInscricao);
        erros.Should().BeEmpty();
        mesclada!.Itens!.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO").Regras!.Restricoes!
            .Single().Entradas!.Single().Valores.Should().Equal("RG", "CIN");
    }

    [Fact]
    public void ComASecaoDosDadosBasicos_ItemRetiradoNaSecao_RecusaSemRepetirCodigo()
    {
        DadoColetadoInput retirado = ConjuntoBasicoDaInscricao.Itens[0] with { DadoCodigo = "CNH_NUMERO" };
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada() with { Itens = [retirado] };
        (_, List<FieldError> erros) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(entrada, DaInscricao);
        erros.Should().ContainSingle(e => e.Error.Code == "EstruturaFormulario.SecaoReservada");
        erros.Should().OnlyContain(e => !e.Error.Message.Contains("CNH_NUMERO", StringComparison.Ordinal));
    }

    [Fact]
    public void ComASecaoDosDadosBasicos_ConteudoCompletado_AceitaRegravacao()
    {
        ConteudoDoModelo antigo = ModeloGravadoAntesDosTresDados();
        ConteudoDoModeloInput entrada = ConjuntoBasicoDoModelo.Mesclar(antigo, Formatos).ParaEntrada();
        (_, List<FieldError> erros) = ConjuntoBasicoDoModelo.ComASecaoDosDadosBasicos(entrada, DaInscricao);
        erros.Should().BeEmpty();
    }

    [Fact]
    public void Ler_ListaDeValoresVazia_RecusaNoCampoDaLista()
    {
        LeituraDoConteudo leitura = new(Formatos);
        ConteudoDoModeloInput entrada = new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []).ParaEntrada() with { Itens = [ItemComOpcoesBuilder.Criar("CNH_ORGAO_EMISSOR")] };
        leitura.Ler(entrada);
        leitura.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
            ("itens[0].regras.restricoes[0].entradas[0].valores", "RestricaoValor.OpcoesVazias"));
    }


    private static ConteudoDoModelo ConteudoComOConjunto() =>
        ConjuntoBasicoDoModelo.Mesclar(new ConteudoDoModelo("Inscrição", [Dados], [], [], [], []), Formatos);

    private static ConteudoDoModelo ModeloGravadoAntesDosTresDados()
    {
        ConteudoDoModelo completo = ConteudoComOConjunto();
        string[] novos = ["SEXO_CIVIL", "IDENTIDADE_GENERO", "ORIENTACAO_SEXUAL"];
        ItemDoModelo[] doConjunto = [.. completo.Itens.Where(i => i.PaginaCodigo == ConjuntoBasicoDaInscricao.CodigoDaSecao && !novos.Contains(i.DadoCodigo))];
        ItemDoModelo[] gravadosAntes =
        [
            .. doConjunto.Select(static (item, ordem) => item with { Ordem = ordem }),
            ItemOpcionalDeBaixaRenda(doConjunto.Length),
        ];
        return completo with { Itens = gravadosAntes };
    }

    private static ItemDoModelo ItemOpcionalDeBaixaRenda(int ordem) =>
        new("BAIXA_RENDA", ordem, "DADOS", new ApresentacaoDoCampo("Baixa renda", TipoDeCampo.SimOuNao), null, new RegrasDoCampo(null, Obrigatoriedade.Nunca, []));

    private static ModeloFormulario ModeloGravado(DeclaracaoDoFormulario declaracao)
    {
        ConteudoDoModelo conteudo = ConjuntoBasicoDoModelo.Mesclar(new ConteudoDoModelo("Modelo", [Secao, Revisao], [], [], [], []), Formatos);
        Result<ModeloFormulario> criado = ModeloFormulario.Criar(
            "MODELO_DO_TESTE", new DescritivoDoModelo("Modelo do teste", null, null), declaracao, conteudo,
            DadosCalculadosDoCatalogo.De(DerivadosDoSistema.ComAsDoSistema([]).Select(static d => new DadoCalculadoDoCatalogo(d.Key, d.Key, "INSCRICAO", d.Value))));
        criado.IsSuccess.Should().BeTrue(string.Join("; ", criado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        return criado.Value!;
    }
}
