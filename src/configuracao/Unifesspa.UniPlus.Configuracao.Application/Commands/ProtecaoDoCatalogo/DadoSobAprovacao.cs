namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O dado do candidato sob o circuito de aprovação da proteção de dados.</summary>
internal sealed class DadoSobAprovacao(DadoCandidato dado) : IItemSobAprovacao
{
    public ItemDaProtecao Item => new(CadastroDoCatalogo.Dado, dado.Id);

    public ProtecaoDeDados Protecao => dado.Protecao;

    public AprovacaoDaProtecao Aprovacao => dado.Aprovacao;

    public Result Solicitar(string ator, DateTimeOffset em) => dado.SolicitarAprovacaoDaProtecao(ator, em);

    public RetratoDoItemDaProtecao Retrato() =>
        new(Item, dado.Codigo, dado.Nome, dado.Protecao, dado.Aprovacao.Ciclo, dado.Aprovacao.ManifestacaoDesfavoravelVigente);

    public Result Decidir(DecisaoFundamentada decisao, string ator, DateTimeOffset em) =>
        decisao.Ato switch
        {
            AtoDaProtecao.Aprovacao => dado.AprovarProtecao(ator, em),
            AtoDaProtecao.AjusteRecomendado => dado.RecomendarAjusteDaProtecao(
                decisao.ClassificacaoRecomendada, decisao.Justificativa?.Valor, ator, em),
            _ => dado.DevolverProtecao(decisao.Justificativa?.Valor, ator, em),
        };
}
