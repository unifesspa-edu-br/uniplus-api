namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaProtecaoDasExigencias;

public sealed class RecusasDaProtecaoDasExigenciasTests
{
    [Fact]
    public void DadosForaDoProcesso_EmExigenciasDiferentes_DevolveTodasAsCausas()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, ["FORA_A"]),
            f => Exigencia(f, "TIPO_B", ClassificacaoDeProtecao.Pessoal, ["FORA_B"]));
        IReadOnlyList<FieldError> causas = ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(processo.Declaracao(), ComCatalogo);
        causas.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("documentosExigidos.exigencias[0].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_A"),
            ("documentosExigidos.exigencias[1].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_B"));
    }

    [Fact]
    public void DadosForaDoProcesso_NaMesmaExigencia_PreservaOrdemDosDados()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, ["FORA_Z", "FORA_A"]));
        IReadOnlyList<FieldError> causas = ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(processo.Declaracao(), ComCatalogo);
        causas.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("documentosExigidos.exigencias[0].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_Z"),
            ("documentosExigidos.exigencias[0].dadosComprovados[1]", DocumentoExigido.DadoComprovadoForaDoProcesso, "FORA_A"));
    }

    [Fact]
    public void ProtecaoInsuficiente_EmDuasExigencias_DevolveTodasAsCausas()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]),
            f => Exigencia(f, "TIPO_B", ClassificacaoDeProtecao.Pessoal, [DadoSensivel]));
        IReadOnlyList<FieldError> causas = ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(processo.Declaracao(), ComCatalogo);
        causas.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("documentosExigidos.exigencias[0]", ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado, DadoSensivel),
            ("documentosExigidos.exigencias[1]", ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado, DadoSensivel));
    }

    [Fact]
    public void ProtecaoInsuficiente_TipoDeDocumentoLongo_MostraCodigoENomeInteiros()
    {
        string tipo = new('A', 45);
        ProcessoSeletivo processo = Processo(f => Exigencia(f, tipo, ClassificacaoDeProtecao.Pessoal, [DadoSensivel]));
        FieldError causa = ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(processo.Declaracao(), ComCatalogo).Single();
        causa.Error.Message.Should().Be($"A exigência do tipo de documento '{tipo}' ({tipo}) é PESSOAL "
            + $"e comprova o dado '{DadoSensivel}', que é SENSIVEL. "
            + "Exija um tipo de documento com ao menos essa proteção ou retire o dado da exigência.");
    }

    [Fact]
    public void UnicoDadoForaDoProcesso_NaoGeraOutraRecusaDeProtecao()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Publico, ["FORA"]));
        ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(processo.Declaracao(), ComCatalogo).Should().ContainSingle();
        ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(processo.Declaracao(), ComCatalogo).Should().BeEmpty();
    }

    [Fact]
    public void ExigenciaRecusadaPelaAprovacao_NaoDeslocaPosicaoSeguinte()
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, ["FORA"]),
            f => Exigencia(f, "TIPO_B", ClassificacaoDeProtecao.Pessoal, [DadoSensivel, "FORA"]));
        ProtecaoVigenteDasExigencias protecao = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid> { processo.Declaracao().Exigencias.DocumentosExigidos[0].Id });
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, protecao).Select(c => c.Field)
            .Should().Equal("documentosExigidos.exigencias[1].dadosComprovados[1]");
        ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, protecao).Select(c => c.Field)
            .Should().Equal("documentosExigidos.exigencias[1]");
    }

    [Theory]
    [InlineData("FORA", false, true)]
    [InlineData(DadoSensivel, true, false)]
    [InlineData(DadoPessoal, false, false)]
    public void Painel_CadaItem_RefleteSuaLista(string dado, bool protecaoVermelha, bool foraVermelho)
    {
        ProcessoSeletivo processo = Processo(f => Exigencia(f, "TIPO_A", ClassificacaoDeProtecao.Pessoal, [dado]));
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        IReadOnlyList<ItemConformidade> itens = ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Com(protecao: ComCatalogo));
        itens.Single(i => i.Codigo == "exigencia_dado_comprovado_fora_do_processo").Ok.Should().Be(!foraVermelho);
        itens.Single(i => i.Codigo == "exigencia_menos_protegida_que_dado_comprovado").Ok.Should().Be(!protecaoVermelha);
        (ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, ComCatalogo).Count > 0).Should().Be(foraVermelho);
        (ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, ComCatalogo).Count > 0).Should().Be(protecaoVermelha);
    }

    [Fact]
    public void ExigenciasForaDaOrdemCanonica_PonteiroApontaPosicaoEnviada()
    {
        ExigenciasLidas lidas = ExigenciasLidasDeTeste.Ler(
            ExigenciasLidasDeTeste.Exigencia(0, "invalida", tipo: "INEXISTENTE"),
            ExigenciasLidasDeTeste.Exigencia(1, "z", tipo: ExigenciasLidasDeTeste.Residencia) with { DadosComprovados = ["FORA"] },
            ExigenciasLidasDeTeste.Exigencia(2, "a") with { DadosComprovados = [DadoSensivel] });
        ConfiguracaoDeclarada baseDaConfiguracao = Processo().Declaracao();
        ConfiguracaoDeclarada configuracao = baseDaConfiguracao.ComExigencias(lidas.Exigencias);
        IEnumerable<FieldError> causas = ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, ComCatalogo)
            .Concat(ProtecaoDasExigencias.RecusasDaProtecaoDasExigencias(configuracao, ComCatalogo));
        PonteiroNoDocumento.Converter(causas, lidas.Origem).Select(c => c.Field).Should().Equal(
            "/documentosExigidos/exigencias/1/dadosComprovados/0", "/documentosExigidos/exigencias/2");
    }
}
