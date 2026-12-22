namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Leiautes;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O catálogo de leiautes: identidade por hash de definição, ativação e o arquivo de envio.
/// </summary>
public sealed class CatalogoDeLeiautesDoInepTests
{
    // Trava a definição publicada do retorno v1: mudar uma coluna, um leitor ou o dicionário de
    // situação exige uma versão nova, nunca a edição da v1.
    private const string HashDoRetornoV1 = "b9814e669a4f476b8b5ba336a5e4f56aa0d30603be667cffd1a7634b6acae24f";

    // Trava a definição publicada do retorno v2, pela mesma razão.
    private const string HashDoRetornoV2 = "5bf663b6770c41db782ac80f28d6201ffe92bbc496377a8a821cc80c3a0f72ca";

    [Fact]
    public void AtendeEdicao_CoberturaComLacuna_ConsideraSomenteRetornosAtivos()
    {
        IReadOnlyList<ColunaDoRetorno> colunas = CatalogoDeLeiautesDoInep.EnemRetornoV1.Colunas;
        LeiauteDeRetornoDoInep primeiro = LeiauteDeRetornoDoInep.Criar("A", "v1", "A", true, colunas, 2020, 2021);
        LeiauteDeRetornoDoInep segundo = LeiauteDeRetornoDoInep.Criar("B", "v1", "B", true, colunas, 2023, 2024);
        LeiauteDeRetornoDoInep desativado = LeiauteDeRetornoDoInep.Criar("C", "v1", "C", false, colunas, 2022, null);
        CatalogoDeLeiautesDoInep catalogo = new([primeiro, segundo, desativado, CatalogoDeLeiautesDoInep.EnemEnvioV1]);

        catalogo.AtendeEdicao(2020).Should().BeTrue();
        catalogo.AtendeEdicao(2022).Should().BeFalse();
        catalogo.AtendeEdicao(2024).Should().BeTrue();
        catalogo.AtendeEdicao(2025).Should().BeFalse();
    }

    [Fact(DisplayName = "o hash da definição publicada do retorno v1 não muda")]
    public void Hash_RetornoV1_EstaFixado()
    {
        CatalogoDeLeiautesDoInep.EnemRetornoV1.Hash.Should().Be(HashDoRetornoV1);
    }

    [Fact(DisplayName = "o hash da definição publicada do retorno v2 não muda")]
    public void Hash_RetornoV2_EstaFixado()
    {
        CatalogoDeLeiautesDoInep.EnemRetornoV2.Hash.Should().Be(HashDoRetornoV2);
    }

    [Fact(DisplayName = "o retorno de 16 campos atende as edições de 2024 em diante")]
    public void AtendeEdicao_RetornoDe16Campos_De2024EmDiante()
    {
        CatalogoDeLeiautesDoInep catalogo = new([CatalogoDeLeiautesDoInep.EnemRetornoV2]);

        catalogo.AtendeEdicao(2023).Should().BeFalse();
        catalogo.AtendeEdicao(2024).Should().BeTrue();
        catalogo.AtendeEdicao(2027).Should().BeTrue();
    }

    [Fact(DisplayName = "a escolha do retorno traz o de 20 campos e depois o de 16")]
    public void Ativos_Retorno_TrazODe20EDepoisODe16()
    {
        IReadOnlyList<ILeiauteDeArquivoDoInep> retornos = CatalogoDeLeiautesDoInep.Padrao.Ativos(TipoDeLeiauteDoInep.Retorno);

        retornos.Cast<LeiauteDeRetornoDoInep>().Select(static l => (l.Versao, l.QuantidadeDeCampos))
            .Should().Equal(("v1", 20), ("v2", 16));
    }

    [Fact(DisplayName = "trocar o leitor de duas colunas muda o hash do leiaute")]
    public void Hash_TrocarLeitores_MudaOHash()
    {
        IReadOnlyList<ColunaDoRetorno> original = CatalogoDeLeiautesDoInep.EnemRetornoV1.Colunas;
        ColunaDoRetorno[] trocadas = [.. original];
        trocadas[3] = original[3] with { Leitor = original[8].Leitor };
        trocadas[8] = original[8] with { Leitor = original[3].Leitor };

        LeiauteDeRetornoDoInep alterado = LeiauteDeRetornoDoInep.Criar("INEP_ENEM_RETORNO", "v1", "alterado", true, trocadas, 2024, null);

        alterado.Hash.Should().NotBe(CatalogoDeLeiautesDoInep.EnemRetornoV1.Hash);
    }

    [Fact(DisplayName = "desativar um leiaute o tira da escolha mas ainda o devolve ao lote que o citou")]
    public void Ativos_LeiauteDesativado_SaiDaEscolhaMasContinuaObtenivel()
    {
        LeiauteDeRetornoDoInep desativado = CatalogoDeLeiautesDoInep.EnemRetornoV1.ComAtivo(false);
        CatalogoDeLeiautesDoInep catalogo = new([CatalogoDeLeiautesDoInep.EnemEnvioV1, desativado]);

        catalogo.Ativos(TipoDeLeiauteDoInep.Retorno).Should().BeEmpty();
        catalogo.Ativos(TipoDeLeiauteDoInep.Envio).Should().ContainSingle();
        catalogo.Obter("INEP_ENEM_RETORNO", "v1", TipoDeLeiauteDoInep.Retorno).Should().NotBeNull();
        catalogo.Obter("INEP_ENEM_RETORNO", "v1", TipoDeLeiauteDoInep.Envio).Should().BeNull();
    }

    [Fact(DisplayName = "desativar o leiaute não muda o hash, que é só da definição")]
    public void Hash_Desativar_NaoMudaOHash()
    {
        CatalogoDeLeiautesDoInep.EnemRetornoV1.ComAtivo(false).Hash.Should().Be(CatalogoDeLeiautesDoInep.EnemRetornoV1.Hash);
    }

    [Fact(DisplayName = "o envio escreve um CPF por linha, com quebra depois de cada uma, sem cabeçalho")]
    public void Escrever_UmCpfPorLinha_SemCabecalho()
    {
        string[] cpfs = [.. PersonasDeTeste.Candidatas.Take(3).Select(p => p.Cpf)];

        byte[] arquivo = EscritorDeArquivoDeEnvio.Escrever(CatalogoDeLeiautesDoInep.EnemEnvioV1, cpfs);

        Encoding.UTF8.GetString(arquivo).Should().Be($"{cpfs[0]}\n{cpfs[1]}\n{cpfs[2]}\n");
    }

    [Fact(DisplayName = "uma definição sem as cinco áreas é recusada na montagem do leiaute")]
    public void Criar_SemTodasAsAreas_Recusa()
    {
        ColunaDoRetorno[] colunas =
        [
            ColunaDoRetorno.NumeroDeInscricaoNoEnem(0),
            ColunaDoRetorno.Cpf(1),
            ColunaDoRetorno.Nota(2, AreaDoEnem.Matematica),
            ColunaDoRetorno.Situacao(3, AreaDoEnem.Matematica, new LeitorDeCodigoDeSituacaoDaProva(new Dictionary<string, SituacaoDaProvaNoEnem>())),
        ];

        Action montar = () => LeiauteDeRetornoDoInep.Criar("X", "v1", "incompleto", true, colunas, 2024, null);

        montar.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "um formato sem coluna de sexo é montado")]
    public void Criar_SemColunaDeSexo_Monta()
    {
        ColunaDoRetorno[] semSexo = [.. CatalogoDeLeiautesDoInep.EnemRetornoV1.Colunas
            .Select(static c => c.Campo == CampoDoRetorno.Sexo ? ColunaDoRetorno.Ignorada(c.Posicao) : c)];

        LeiauteDeRetornoDoInep montado = LeiauteDeRetornoDoInep.Criar("X", "v1", "sem sexo", true, semSexo, 2024, null);

        montado.Colunas.Should().NotContain(static c => c.Campo == CampoDoRetorno.Sexo);
    }

    [Fact(DisplayName = "um formato com duas colunas de sexo é recusado na montagem")]
    public void Criar_DuasColunasDeSexo_Recusa()
    {
        ColunaDoRetorno[] colunas = [.. CatalogoDeLeiautesDoInep.EnemRetornoV1.Colunas
            .Select(static c => c.Posicao == 13 ? ColunaDoRetorno.Sexo(c.Posicao) : c)];

        Action montar = () => LeiauteDeRetornoDoInep.Criar("X", "v1", "sexo duas vezes", true, colunas, 2024, null);

        montar.Should().Throw<ArgumentException>();
    }
}
