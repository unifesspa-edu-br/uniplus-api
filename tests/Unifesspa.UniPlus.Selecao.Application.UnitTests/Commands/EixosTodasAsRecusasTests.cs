namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EixosTodasAsRecusasTests
{
    [Fact]
    public void Conferir_DoisEixosEmDuasVersoes_DevolveCadaTrocaUmaVez()
    {
        DadoColetado publicado = Item(TipoDeCampo.Data, "PESSOAL");
        DadosDasVersoesPublicadas publicadas = VersoesPublicadasDeTeste.SemEixosCongelados(
            [VersoesPublicadasDeTeste.Versao([], [publicado]), VersoesPublicadasDeTeste.Versao([], [publicado])]);
        DadoColetado novo = Item(TipoDeCampo.Numero, "IDENTIFICADOR");

        IReadOnlyList<FieldError> erros = ConferenciaDosEixosDosDadosColetados.Conferir(publicadas, [new(novo, "itens[0]")], null, []);

        erros.Select(static erro => (erro.Field, erro.Error)).Should().Equal(
            ("itens[0]", new TrocaDeEixo("DADO", "tipo de campo", "DATA").ParaErro()),
            ("itens[0]", new TrocaDeEixo("DADO", "classificação de proteção", "PESSOAL").ParaErro()));
    }

    private static DadoColetado Item(TipoDeCampo tipo, string classificacao) => DadoColetadoDeTeste.Coletando("DADO", 0)
        .DoTipo(tipo).ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao(classificacao).Construir();
}
