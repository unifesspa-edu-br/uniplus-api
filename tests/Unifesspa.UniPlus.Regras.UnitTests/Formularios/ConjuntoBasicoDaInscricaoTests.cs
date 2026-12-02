namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O formulário de inscrição coleta o conjunto básico do candidato numa seção reservada: o envio
/// pode omitir ou repetir os itens dela, nunca alterá-los, e os itens do cliente ficam depois dela.
/// </summary>
public class ConjuntoBasicoDaInscricaoTests : TestesDeAvaliacao
{
    private static readonly int Teto = ConjuntoBasicoDaInscricao.Itens.Count;

    [Theory(DisplayName = "Os itens do cliente sobem acima da seção só quando colidem com ela, e os básicos omitidos entram")]
    [InlineData(0, false)]
    [InlineData(28, false)]
    [InlineData(40, false)]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void MesclarItens_ItemDoCliente_SobeSoQuandoColide(int ordem, bool relativaAoLimite)
    {
        int proximaOrdem = ConjuntoBasicoDaInscricao.Itens.Max(static i => i.Ordem.GetValueOrDefault()) + 1;
        int ordemEnviada = relativaAoLimite ? proximaOrdem + ordem : ordem;
        (IReadOnlyList<DadoColetadoInput> itens, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [ItemDoCliente("QUILOMBOLA", ordemEnviada)], [], ConjuntoBasicoDaInscricao.Itens);

        erros.Should().BeEmpty();
        itens.Should().HaveCount(Teto + 1);
        itens.Single(static i => i.DadoCodigo == "QUILOMBOLA").Ordem.Should().Be(Math.Max(proximaOrdem, ordemEnviada));
        itens.Where(static i => ConjuntoBasicoDaInscricao.Dados.Contains(i.DadoCodigo)).Should().Equal(ConjuntoBasicoDaInscricao.Itens);
    }

    [Fact(DisplayName = "A data de nascimento vem entre CPF e documento de identificação")]
    public void Itens_DataDeNascimento_FicaDepoisDoCpf()
    {
        string[] codigos = [.. ConjuntoBasicoDaInscricao.Itens.Select(static i => i.DadoCodigo)];

        codigos.SkipWhile(static codigo => codigo != "CPF").Take(3)
            .Should().Equal("CPF", "DATA_NASCIMENTO", "DOCUMENTO_IDENTIFICACAO");
    }

    [Fact(DisplayName = "A seção gravada na ordem antiga passa a ter a data de nascimento depois do CPF")]
    public void Referencia_DataDeNascimentoNaOrdemAntiga_VoltaDepoisDoCpf()
    {
        DadoColetadoInput[] itens = [.. ConjuntoBasicoDaInscricao.Itens];
        DadoColetadoInput nascimento = itens.Single(static i => i.DadoCodigo == "DATA_NASCIMENTO");
        List<DadoColetadoInput> antigos = [.. itens.Where(static i => i.DadoCodigo != "DATA_NASCIMENTO")];
        antigos.Insert(antigos.FindIndex(static i => i.DadoCodigo == "NATURALIDADE_UF"), nascimento);
        IReadOnlyList<DadoColetadoInput> referencia = ConjuntoBasicoDaInscricao.Referencia(
            antigos.Select(static (item, ordem) => item with { Ordem = ordem }));

        referencia.Select(static i => i.DadoCodigo).Should().Equal(itens.Select(static i => i.DadoCodigo));
        referencia.Select(static i => i.Ordem.GetValueOrDefault()).Should().Equal(Enumerable.Range(0, itens.Length));
    }

    [Fact(DisplayName = "O conjunto básico traz o sexo biológico, o sexo civil, a identidade de gênero e a orientação sexual, obrigatórios")]
    public void Itens_TrazOsQuatroDadosDeSexoEGenero()
    {
        string[] codigos = ["SEXO", "SEXO_CIVIL", "IDENTIDADE_GENERO", "ORIENTACAO_SEXUAL"];

        ConjuntoBasicoDaInscricao.Dados.Should().Contain(codigos);
        IReadOnlyList<DadoColetadoInput> itens = [.. codigos.Select(c => ConjuntoBasicoDaInscricao.Itens.Single(i => i.DadoCodigo == c))];
        itens.Select(static i => i.Apresentacao!.Rotulo).Should().Equal("Sexo biológico", "Sexo civil", "Identidade de gênero", "Orientação sexual");
        itens.Should().OnlyContain(static i => i.Regras!.Obrigatoriedade!.Tipo == TipoObrigatoriedade.Sempre.Codigo() && i.PaginaCodigo == ConjuntoBasicoDaInscricao.CodigoDaSecao);
    }

    [Fact(DisplayName = "O grupo do cliente que colide com a seção sobe com os itens")]
    public void MesclarItens_GrupoQueColide_Sobe()
    {
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO", 1).ComRotulo("Composição familiar").NaSecao("DADOS")
            .ComOcorrencias(1).Construir();

        (_, IReadOnlyList<GrupoColetadoInput> grupos, _) = ConjuntoBasicoDaInscricao.MesclarItens(
            [ItemDoCliente("QUILOMBOLA", 0)], [grupo], ConjuntoBasicoDaInscricao.Itens);

        grupos.Should().ContainSingle().Which.Ordem.Should().Be(Teto + 1);
    }

    [Fact(DisplayName = "Item e grupo do cliente na seção reservada são recusados, cada um no seu campo")]
    public void MesclarItens_ClienteNaSecaoReservada_Recusa()
    {
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO", 30).ComRotulo("Composição familiar")
            .NaSecao(ConjuntoBasicoDaInscricao.CodigoDaSecao).ComOcorrencias(1).Construir();

        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [ItemDoCliente("QUILOMBOLA", 30) with { PaginaCodigo = ConjuntoBasicoDaInscricao.CodigoDaSecao }], [grupo], ConjuntoBasicoDaInscricao.Itens);

        erros.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("itens[0].paginaCodigo", EstruturaFormularioErrorCodes.SecaoReservada),
            ("grupos[0].paginaCodigo", EstruturaFormularioErrorCodes.SecaoReservada),
        ]);
    }

    [Fact(DisplayName = "O item básico repetido como está é aceito, mesmo com espaços e listas vazias")]
    public void MesclarItens_BasicoRepetidoComoEsta_Aceita()
    {
        DadoColetadoInput nome = ConjuntoBasicoDaInscricao.Itens[0];

        (IReadOnlyList<DadoColetadoInput> itens, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [nome with
            {
                Apresentacao = nome.Apresentacao! with { Rotulo = $" {nome.Apresentacao.Rotulo} " },
                Regras = nome.Regras! with { Exibicao = [], Restricoes = [] },
            }],
            [],
            ConjuntoBasicoDaInscricao.Itens);

        erros.Should().BeEmpty();
        itens.Should().HaveCount(Teto);
    }

    [Fact(DisplayName = "O item básico enviado sem regras repete o básico sempre obrigatório e sem condição")]
    public void MesclarItens_BasicoSemRegras_Aceita()
    {
        DadoColetadoInput nome = ConjuntoBasicoDaInscricao.Itens[0];

        (IReadOnlyList<DadoColetadoInput> itens, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [nome with { Regras = null }], [], ConjuntoBasicoDaInscricao.Itens);

        erros.Should().BeEmpty();
        itens.Single(static i => i.DadoCodigo == ConjuntoBasicoDaInscricao.Nome).Regras.Should().NotBeNull();
    }

    [Fact(DisplayName = "O item básico enviado sem apresentação é recusado como alteração: o tipo de campo é dele")]
    public void MesclarItens_BasicoSemApresentacao_Recusa()
    {
        DadoColetadoInput nome = ConjuntoBasicoDaInscricao.Itens[0];

        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [nome with { Apresentacao = null }], [], ConjuntoBasicoDaInscricao.Itens);

        erros.Should().ContainSingle().Which.Error.Code.Should().Be(EstruturaFormularioErrorCodes.DadoBasicoAlterado);
    }

    [Theory(DisplayName = "O item básico alterado é recusado na posição do envio")]
    [InlineData("obrigatoriedade")]
    [InlineData("secao")]
    [InlineData("exibicao")]
    public void MesclarItens_BasicoAlterado_Recusa(string alteracao)
    {
        DadoColetadoInput alterado = NomeAlterado(alteracao);

        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [ItemDoCliente("QUILOMBOLA", 30), alterado], [], ConjuntoBasicoDaInscricao.Itens);

        erros.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "itens[1]",
            Error = new { Code = EstruturaFormularioErrorCodes.DadoBasicoAlterado },
        });
    }

    [Fact(DisplayName = "O item básico com valor de condição alterado é recusado")]
    public void MesclarItens_BasicoComCondicaoAlterada_Recusa()
    {
        DadoColetadoInput item = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "CIN_DATA_VALIDADE");
        IReadOnlyList<CondicaoPrecondicaoInput> clausula = item.Regras!.Exibicao![0];
        CondicaoPrecondicaoInput alterada = clausula[0] with { Valor = JsonSerializer.SerializeToElement("OUTRO") };
        DadoColetadoInput enviado = item with { Regras = item.Regras with { Exibicao = [[alterada, .. clausula.Skip(1)]] } };

        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens([enviado], [], ConjuntoBasicoDaInscricao.Itens);

        erros.Should().ContainSingle().Which.Error.Code.Should().Be(EstruturaFormularioErrorCodes.DadoBasicoAlterado);
    }

    [Fact(DisplayName = "O item básico gravado com ordem e rótulo antigos é repetível e entra pela referência")]
    public void MesclarItens_BasicoComOrdemERotuloAntigos_EntraPelaReferencia()
    {
        DadoColetadoInput sexo = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "SEXO");

        (IReadOnlyList<DadoColetadoInput> itens, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [sexo with { Ordem = 40, Apresentacao = sexo.Apresentacao! with { Rotulo = "Sexo" } }], [], ConjuntoBasicoDaInscricao.Itens);

        erros.Should().BeEmpty();
        itens.Should().HaveCount(Teto);
        itens.Single(static i => i.DadoCodigo == "SEXO").Should().Be(sexo);
    }

    [Fact(DisplayName = "O item básico com condição sem valor é recusado como alteração, sem erro")]
    public void MesclarItens_BasicoComCondicaoSemValor_Recusa()
    {
        DadoColetadoInput nomeSocial = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL");

        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(
            [nomeSocial with { Regras = nomeSocial.Regras! with { Exibicao = [[new CondicaoPrecondicaoInput("DESEJA_NOME_SOCIAL", "IGUAL", default)]] } }],
            [],
            ConjuntoBasicoDaInscricao.Itens);

        erros.Should().ContainSingle().Which.Error.Code.Should().Be(EstruturaFormularioErrorCodes.DadoBasicoAlterado);
    }

    [Fact(DisplayName = "A referência é o item gravado na seção; o básico gravado fora dela não é referência")]
    public void Referencia_SoOGravadoNaSecao()
    {
        DadoColetadoInput nome = ConjuntoBasicoDaInscricao.Itens[0];
        DadoColetadoInput nomeNaSecao = nome with { Apresentacao = nome.Apresentacao! with { Ajuda = "Como está no documento." } };
        DadoColetadoInput sexoForaDaSecao = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "SEXO") with { PaginaCodigo = "DADOS" };

        IReadOnlyList<DadoColetadoInput> referencia = ConjuntoBasicoDaInscricao.Referencia([nomeNaSecao, sexoForaDaSecao]);

        referencia.Should().HaveCount(Teto);
        referencia[0].Apresentacao!.Ajuda.Should().Be("Como está no documento.");
        referencia.Single(static i => i.DadoCodigo == "SEXO").PaginaCodigo.Should().Be(ConjuntoBasicoDaInscricao.CodigoDaSecao);
    }

    [Fact(DisplayName = "A referência refaz a ordem e o rótulo do conjunto, a partir da menor ordem gravada, e preserva o resto")]
    public void Referencia_GravadoForaDeOrdem_VoltaAoConjunto()
    {
        const int inicio = 5;
        string[] codigos = [.. ConjuntoBasicoDaInscricao.Itens.Select(static i => i.DadoCodigo)];
        string[] sexoENoFim = [.. codigos.Where(static c => c != "SEXO"), "SEXO"];
        IEnumerable<DadoColetadoInput> gravados = sexoENoFim.Select((codigo, posicao) =>
            ComOrdemRotuloEAjuda(ConjuntoBasicoDaInscricao.Itens.Single(i => i.DadoCodigo == codigo), inicio + posicao, codigo == "SEXO" ? "Sexo" : "Antigo", "Ajuda gravada."));

        IReadOnlyList<DadoColetadoInput> referencia = ConjuntoBasicoDaInscricao.Referencia(gravados);

        referencia.Select(static i => i.DadoCodigo).Should().Equal(codigos);
        referencia.Select(static i => i.Ordem.GetValueOrDefault()).Should().Equal(Enumerable.Range(inicio, Teto));
        referencia.Select(static i => i.Apresentacao!.Rotulo).Should().Equal(ConjuntoBasicoDaInscricao.Itens.Select(static i => i.Apresentacao!.Rotulo));
        referencia.Should().OnlyContain(static i => i.Apresentacao!.Ajuda == "Ajuda gravada.");
    }

    [Theory(DisplayName = "A seção omitida entra na primeira posição, e as páginas do cliente sobem só quando colidem")]
    [InlineData(0, 1)]
    [InlineData(3, 3)]
    public void MesclarPaginas_SecaoOmitida_Entra(int ordemEnviada, int ordemGravada)
    {
        PaginaDoFormularioInput dados = new("DADOS", ordemEnviada, TipoPaginaFormulario.Secao.Codigo(), new ApresentacaoDaPaginaInput("Dados"));

        (IReadOnlyList<PaginaDoFormularioInput> paginas, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarPaginas([dados], ConjuntoBasicoDaInscricao.Secao);

        erros.Should().BeEmpty();
        paginas.Should().Contain(ConjuntoBasicoDaInscricao.Secao);
        paginas.Single(static e => e.Codigo == "DADOS").Ordem.Should().Be(ordemGravada);
    }

    [Theory(DisplayName = "A seção enviada igual à gravada é aceita; alterada, é recusada")]
    [InlineData(false)]
    [InlineData(true)]
    public void MesclarPaginas_SecaoEnviada_SoComoEsta(bool alterada)
    {
        PaginaDoFormularioInput secao = alterada ? ConjuntoBasicoDaInscricao.Secao with { Apresentacao = new ApresentacaoDaPaginaInput("Identificação", null, null) } : ConjuntoBasicoDaInscricao.Secao;

        (_, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarPaginas([secao], ConjuntoBasicoDaInscricao.Secao);

        erros.Select(static e => e.Error.Code).Should().Equal(alterada ? [EstruturaFormularioErrorCodes.SecaoReservadaAlterada] : []);
    }

    [Theory(DisplayName = "O estrangeiro não vê RG nem naturalidade, informa passaporte e RNM; o CPF é obrigatório de todos")]
    [InlineData("ESTRANGEIRO", Ternario.Falso, Ternario.Verdadeiro)]
    [InlineData("NATO", Ternario.Verdadeiro, Ternario.Falso)]
    [InlineData("NATURALIZADO", Ternario.Verdadeiro, Ternario.Falso)]
    public void Avaliar_PelaNacionalidade(string nacionalidade, Ternario rgVisivel, Ternario documentosDoEstrangeiro)
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", nacionalidade), ("DOCUMENTO_IDENTIFICACAO", "RG"));

        Item(avaliacao, "RG_NUMERO").Visivel.Should().Be(rgVisivel);
        Item(avaliacao, "NATURALIDADE_MUNICIPIO").Visivel.Should().Be(rgVisivel);
        Item(avaliacao, "PASSAPORTE_NUMERO").Visivel.Should().Be(documentosDoEstrangeiro);
        Item(avaliacao, "PASSAPORTE_NUMERO").Obrigatorio.Should().Be(documentosDoEstrangeiro);
        Item(avaliacao, "RNM_NUMERO").Visivel.Should().Be(documentosDoEstrangeiro);
        Item(avaliacao, "RNM_NUMERO").Obrigatorio.Should().Be(documentosDoEstrangeiro);
        Item(avaliacao, "CPF").Visivel.Should().Be(Ternario.Verdadeiro);
        Item(avaliacao, "CPF").Obrigatorio.Should().Be(Ternario.Verdadeiro);
    }

    [Theory(DisplayName = "O nome social só aparece para quem deseja usá-lo, e o nome do pai é opcional")]
    [InlineData(true, Ternario.Verdadeiro)]
    [InlineData(false, Ternario.Falso)]
    public void Avaliar_NomeSocialPelaPergunta(bool deseja, Ternario visivel)
    {
        AvaliacaoFormulario avaliacao = Avaliar(("DESEJA_NOME_SOCIAL", deseja));

        Item(avaliacao, "NOME_SOCIAL").Visivel.Should().Be(visivel);
        Item(avaliacao, "NOME_PAI").Obrigatorio.Should().Be(Ternario.Falso);
    }

    [Theory(DisplayName = "O formulário que serve à fase de inscrição, obrigatório ou não, substitui a ajuda do nome social pela orientação da conta")]
    [InlineData(true)]
    [InlineData(false)]
    public void AjudaDoCampo_NomeSocial_ServeAInscricao_OrientaPelaConta(bool obrigatorio) =>
        ConjuntoBasicoDaInscricao.AjudaDoCampo(
            new DeclaracaoDoFormulario(ServeAFaseDeInscricao: true, obrigatorio), ConjuntoBasicoDaInscricao.NomeSocial, "Ajuda gravada.")
            .Should().Contain("Meu perfil");

    [Theory(DisplayName = "O formulário que não serve à fase de inscrição mantém a ajuda gravada do nome social")]
    [InlineData(true)]
    [InlineData(false)]
    public void AjudaDoCampo_NomeSocial_NaoServeAInscricao_ValeAGravada(bool obrigatorio) =>
        ConjuntoBasicoDaInscricao.AjudaDoCampo(
            new DeclaracaoDoFormulario(ServeAFaseDeInscricao: false, obrigatorio), ConjuntoBasicoDaInscricao.NomeSocial, "Ajuda gravada.")
            .Should().Be("Ajuda gravada.");

    [Fact(DisplayName = "A ajuda dos demais campos é a gravada, em qualquer declaração")]
    public void AjudaDoCampo_OutroCampo_ValeAGravada() =>
        ConjuntoBasicoDaInscricao.AjudaDoCampo(DeclaracaoDoFormulario.DaInscricao, ConjuntoBasicoDaInscricao.Nome, "Ajuda gravada.")
            .Should().Be("Ajuda gravada.");

    [Theory(DisplayName = "O nome do órgão emissor só é pedido, e obrigatório, a quem escolhe Outro na lista")]
    [InlineData("NATO", "OUTRO", Ternario.Verdadeiro)]
    [InlineData("NATO", "SSP", Ternario.Falso)]
    [InlineData("ESTRANGEIRO", "OUTRO", Ternario.Falso)]
    public void Avaliar_NomeDoOrgaoEmissorPeloOutro(string nacionalidade, string orgao, Ternario pedido)
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", nacionalidade), ("DOCUMENTO_IDENTIFICACAO", "RG"), ("RG_ORGAO_EMISSOR", orgao));

        Item(avaliacao, "RG_ORGAO_EMISSOR_OUTRO").Visivel.Should().Be(pedido);
        Item(avaliacao, "RG_ORGAO_EMISSOR_OUTRO").Obrigatorio.Should().Be(pedido);
    }

    [Theory(DisplayName = "O nome do órgão emissor tem até 60 caracteres")]
    [InlineData(60, false)]
    [InlineData(61, true)]
    public void Avaliar_NomeDoOrgaoEmissorLongo_Viola(int tamanho, bool viola)
    {
        AvaliacaoFormulario avaliacao = Avaliar(
            ("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "RG"), ("RG_ORGAO_EMISSOR", "OUTRO"), ("RG_ORGAO_EMISSOR_OUTRO", new string('A', tamanho)));

        Item(avaliacao, "RG_ORGAO_EMISSOR_OUTRO").RestricoesVioladas.Any(static r => r is TamanhoTexto).Should().Be(viola);
    }

    [Theory(DisplayName = "As datas de nascimento e de emissão do RG ficam entre 120 anos antes do envio e o dia do envio")]
    [InlineData("DATA_NASCIMENTO", "2026-10-11", false)]
    [InlineData("DATA_NASCIMENTO", "2026-10-12", true)]
    [InlineData("DATA_NASCIMENTO", "1906-10-11", false)]
    [InlineData("DATA_NASCIMENTO", "1906-10-10", true)]
    [InlineData("RG_DATA_EMISSAO", "2027-01-10", true)]
    [InlineData("RG_DATA_EMISSAO", "5244-05-04", true)]
    [InlineData("RG_DATA_EMISSAO", "2010-03-15", false)]
    public void Avaliar_DataForaDaFaixaPlausivel_Viola(string dado, string data, bool viola)
    {
        EnvioDasRespostas envio = new(
            new DateTimeOffset(2026, 10, 11, 14, 0, 0, TimeSpan.Zero), TimeZoneInfo.FindSystemTimeZoneById("America/Belem"));

        AvaliacaoFormulario avaliacao = Avaliar(envio, ("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "RG"), (dado, data));

        Item(avaliacao, dado).RestricoesVioladas.Any(static r => r is FaixaDeData).Should().Be(viola);
    }

    private static DadoColetadoInput NomeAlterado(string alteracao)
    {
        DadoColetadoInput nome = ConjuntoBasicoDaInscricao.Itens[0];
        return alteracao switch
        {
            "obrigatoriedade" => nome with { Regras = nome.Regras! with { Obrigatoriedade = new ObrigatoriedadeInput(TipoObrigatoriedade.Nunca.Codigo()) } },
            "secao" => nome with { PaginaCodigo = "DADOS" },
            _ => nome with
            {
                Regras = nome.Regras! with { Exibicao = [[new CondicaoPrecondicaoInput("NACIONALIDADE", "IGUAL", JsonSerializer.SerializeToElement("NATO"))]] },
            },
        };
    }

    private static DadoColetadoInput ItemDoCliente(string dado, int ordem) =>
        EntradaDoDadoColetadoDeTeste.Coletando(dado, ordem).NaSecao("DADOS").Construir();

    private static DadoColetadoInput ComOrdemRotuloEAjuda(DadoColetadoInput item, int ordem, string rotulo, string ajuda) =>
        item with { Ordem = ordem, Apresentacao = item.Apresentacao! with { Rotulo = rotulo, Ajuda = ajuda } };

    private static AvaliacaoItem Item(AvaliacaoFormulario avaliacao, string dado) => avaliacao.Itens.Single(i => i.DadoCodigo == dado);

    /// <summary>Avalia a seção como a constante a declara, lida pelo mesmo caminho da escrita.</summary>
    private AvaliacaoFormulario Avaliar(params (string Dado, object Valor)[] respostas) => Avaliar(envio: null, respostas);

    private AvaliacaoFormulario Avaliar(EnvioDasRespostas? envio, params (string Dado, object Valor)[] respostas) =>
        AvaliarDefinicao(DefinicaoDaSecao(), new EntradaAvaliacaoFormulario(
            respostas.ToDictionary(static r => r.Dado, static r => JsonSerializer.SerializeToElement(r.Valor), StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal),
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
            Envio: envio));

    private static DefinicaoFormulario DefinicaoDaSecao() =>
        new([new DefinicaoPagina(ConjuntoBasicoDaInscricao.CodigoDaSecao, exibicao: null, [.. ConjuntoBasicoDaInscricao.Itens.Select(DefinicaoDoItem)])], termos: [], derivacoes: []);

    private static DefinicaoItem DefinicaoDoItem(DadoColetadoInput item)
    {
        RegrasDoCampoInput regras = item.Regras!;
        PredicadoDnf? obrigatoriedade = EntradaDeRegras.Predicado(regras.Obrigatoriedade!.Predicado).Value;
        return new DefinicaoItem(
            item.DadoCodigo,
            EntradaDeRegras.Predicado(regras.Exibicao).Value,
            EntradaDeRegras.Obrigatoriedade(regras.Obrigatoriedade.Tipo, obrigatoriedade)!,
            [.. (regras.Restricoes ?? []).Select(static r => EntradaDeRegras.Restricao(r).Value!)]);
    }
}
