namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.InscricaoDeTeste;

public sealed class SalvamentoDoFormularioDaInscricaoTests
{
    [Fact]
    public void Salvar_RecusasIndependentes_AcumulaNaOrdem()
    {
        Inscricao inscricao = NovaInscricao();
        Dictionary<string, JsonElement> respostas = Respostas(("INEXISTENTE", "valor"), ("CPF", "33257350376"));
        AceiteDeTermo aceite = new(FormularioDeTeste.CodigoDaInscricao, "INEXISTENTE", Guid.NewGuid(), "hash");
        PreenchimentoDoCandidato recebido = PreenchimentoDoCandidato.ParaValidacao(
            OpcoesDeCursoDaInscricao.Reidratar(Guid.NewGuid(), null), respostas, SemGrupos(), [aceite]);
        Result<FormularioDaInscricao> resultado = inscricao.Formulario.Salvar(recebido, Admitidas, inscricao.Titular);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            InscricaoErrorCodes.DadoForaDoFormulario, InscricaoErrorCodes.CpfDiferenteDoDono,
            InscricaoErrorCodes.OfertaForaDoProcesso, InscricaoErrorCodes.AceiteForaDoFormulario);
    }

    [Fact]
    public void Salvar_ValorOcultoForaDoTipo_DescartaValor()
    {
        Inscricao inscricao = NovaInscricao();
        Dictionary<string, JsonElement> respostas = new() { ["DESEJA_NOME_SOCIAL"] = JsonSerializer.SerializeToElement("inválido") };
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Itens = [new AvaliacaoItem("DESEJA_NOME_SOCIAL", "PAGINA", Ternario.Falso, Ternario.Falso, [])],
        };
        PreenchimentoDoCandidato recebido = Recebido(respostas, SemGrupos(), SemAceites()).ComAvaliacao(avaliacao);
        Result<FormularioDaInscricao> resultado = inscricao.Formulario.Salvar(recebido, Admitidas, inscricao.Titular);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Preenchimento.Respostas.Should().NotContainKey("DESEJA_NOME_SOCIAL");
    }

    [Fact]
    public void Salvar_DocumentoAusenteNoCorpo_PreservaValorGravado()
    {
        Inscricao inscricao = NovaInscricao();
        PreenchimentoDoCandidato primeiro = Recebido(Respostas(("RG_NUMERO", "123456")), SemGrupos(), SemAceites());
        FormularioDaInscricao formulario = inscricao.Formulario.Salvar(primeiro, Admitidas, inscricao.Titular).Value!;
        PreenchimentoDoCandidato segundo = Recebido(Respostas(), SemGrupos(), SemAceites());
        Result<FormularioDaInscricao> resultado = formulario.Salvar(segundo, Admitidas, inscricao.Titular);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Preenchimento.Respostas["RG_NUMERO"].GetString().Should().Be("123456");
    }

    [Fact]
    public void Salvar_PreenchimentoValido_AplicaOpcoesRespostasGruposEAceites()
    {
        Inscricao inscricao = NovaInscricao();
        AceiteDeTermo aceite = new(FormularioDeTeste.CodigoDaInscricao, TermoLgpd, VersaoDoTermoLgpd, HashDoTermoLgpd);
        PreenchimentoDoCandidato recebido = Recebido(Respostas(), FamiliaComMembro(("TELEFONE", "11999999999")), [aceite]);
        Result<FormularioDaInscricao> resultado = inscricao.Formulario.Salvar(recebido, Admitidas, inscricao.Titular);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Preenchimento.Opcoes.Primeira.Should().Be(OfertaDoProcesso);
        resultado.Value.Preenchimento.Respostas.Should().ContainKey("NOME_SOCIAL");
        resultado.Value.Preenchimento.Grupos.Should().ContainKey("COMPOSICAO_FAMILIAR");
        resultado.Value.Preenchimento.Aceites.Should().ContainSingle().Which.Should().Be(aceite);
        resultado.Value.DefinicoesDasRespostas.Should().ContainKey("NOME_SOCIAL");
    }
}
