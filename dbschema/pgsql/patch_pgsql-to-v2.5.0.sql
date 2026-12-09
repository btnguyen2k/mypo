CREATE TABLE mypo_corp_actions (
    action_id varchar(48) NOT NULL,
    portfolio_id varchar(48) NOT NULL,
    action_type varchar(16) NOT NULL,
    action_time timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ref_symbol varchar(16) NOT NULL,
    ref_market_id varchar(16) NOT NULL,
    stock_ratio_before numeric(20,6) NOT NULL DEFAULT 0,
    stock_ratio_after numeric(20,6) NOT NULL DEFAULT 0,
    stock_price numeric(20,6) NOT NULL DEFAULT 0,
    action_desc varchar(256) NULL,
    action_metadata jsonb NULL,
    is_settled boolean NOT NULL DEFAULT FALSE,
    created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    concurrency_stamp varchar(48) NULL,
    CONSTRAINT pk_mypo_corp_actions PRIMARY KEY (action_id),
    CONSTRAINT fk_mypo_corp_actions_portfolio_id_mypo_portfolio_id FOREIGN KEY (portfolio_id) REFERENCES mypo_portfolio (portfolio_id) ON DELETE CASCADE
);
CREATE INDEX idx_mypo_corp_actions_portfolio_id ON mypo_corp_actions (portfolio_id);
CREATE INDEX idx_mypo_corp_actions_portfolio_id_action_time ON mypo_corp_actions (portfolio_id, action_time);
